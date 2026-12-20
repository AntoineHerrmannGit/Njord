using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>
/// One socket connection of a client to the router, from the handshake until it is lost or closed. Sending only
/// queues: the link writes in the background, in order. Frames delivered by the router reach the client's
/// subscriptions in the order received. The loss of a welcomed connection is reported, for reconnection.
/// </summary>
internal sealed class SocketConnection : ITransportMessageHandler, IAsyncDisposable
{
    private readonly SocketLink _link;
    private readonly IFrameReceiver _receiver;
    private readonly string _socketPath;
    private readonly Action<SocketConnection, Exception?> _onLost;
    private readonly ConcurrentDictionary<long, TaskCompletionSource> _pendingFlushes = new();
    private readonly ConcurrentDictionary<long, TaskCompletionSource<IReadOnlyList<BusGap>>> _pendingReplays = new();
    private readonly TaskCompletionSource<TimeSpan> _welcome = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _lastFlushId;
    private long _lastReplayId;
    private volatile bool _isClosed;
    private volatile bool _isDisposing;

    private SocketConnection(SocketLink link, IFrameReceiver receiver, string socketPath, Action<SocketConnection, Exception?> onLost)
    {
        _link = link;
        _receiver = receiver;
        _socketPath = socketPath;
        _onLost = onLost;
    }

    /// <summary>True once the socket is closed, from either end.</summary>
    public bool IsClosed
        => _isClosed;

    #region Handshake

    /// <summary>
    /// Opens a connection to the router on <paramref name="socketPath"/>: connects, says hello with the contracts of
    /// the process, waits for the welcome, then watches the liveness of the router.
    /// </summary>
    /// <exception cref="SocketException">No router listens on the socket.</exception>
    /// <exception cref="TimeoutException">The router did not answer the handshake in time.</exception>
    /// <exception cref="BusHandshakeException">The router refused the process.</exception>
    /// <exception cref="BusDisconnectedException">The router closed the connection during the handshake.</exception>
    public static async Task<SocketConnection> OpenAsync(
        string socketPath, BusCatalogSet catalogs, SocketBusSettings settings, TimeProvider timeProvider, IFrameReceiver receiver,
        Action<SocketConnection, Exception?> onLost, CancellationToken cancellationToken)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        var connection = new SocketConnection(new SocketLink(socket, timeProvider, settings.QueueLimits), receiver, socketPath, onLost);
        connection._link.Start(connection);
        try
        {
            await connection.GreetAsync(catalogs, settings.Liveness, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return connection;
    }

    private async Task GreetAsync(BusCatalogSet catalogs, BusLiveness liveness, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        Enqueue(TransportMessage.Hello(TransportCodec.ProtocolVersion, liveness.DeadAfterFor(Debugger.IsAttached), catalogs));
        TimeSpan routerDeadAfter;
        try
        {
            routerDeadAfter = await _welcome.Task.WaitAsync(liveness.HandshakeTimeout, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"The socket '{_socketPath}' did not answer the bus handshake within {liveness.HandshakeTimeout}.", exception);
        }

        _link.WatchPeer(liveness.HeartbeatInterval, routerDeadAfter);
    }

    #endregion

    #region Sending

    /// <summary>Queues a frame for the router, waiting for room while the send queue is at its bound.</summary>
    /// <exception cref="BusDisconnectedException">The connection to the router is lost.</exception>
    public async ValueTask SendAsync(BusFrame frame, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (!await _link.EnqueueAsync(TransportMessage.Publish(frame), cancellationToken).ConfigureAwait(false))
        {
            throw Lost();
        }
    }

    /// <exception cref="BusDisconnectedException">The connection to the router is lost.</exception>
    public void Subscribe(SubscriptionRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        Enqueue(TransportMessage.Subscribe(route));
    }

    /// <summary>Withdraws a subscription; nothing to do once the connection is lost, the router forgot it.</summary>
    public void Unsubscribe(long subscriptionId)
        => _link.TryEnqueue(TransportMessage.Unsubscribe(subscriptionId));

    /// <exception cref="BusDisconnectedException">The connection to the router is lost.</exception>
    public async ValueTask FlushAsync(CancellationToken cancellationToken)
    {
        var flushId = Interlocked.Increment(ref _lastFlushId);
        var flushed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFlushes[flushId] = flushed;
        try
        {
            Enqueue(TransportMessage.Flush(flushId));
            if (_isClosed)
            {
                flushed.TrySetException(Lost());
            }

            await flushed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _pendingFlushes.TryRemove(flushId, out _);
        }
    }

    /// <summary>Asks the router again for the events a subscription missed; completes once they were all delivered.</summary>
    /// <exception cref="BusDisconnectedException">The connection to the router is lost.</exception>
    public async ValueTask<IReadOnlyList<BusGap>> ReplayAsync(ReplayRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var requestId = Interlocked.Increment(ref _lastReplayId);
        var replayed = new TaskCompletionSource<IReadOnlyList<BusGap>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingReplays[requestId] = replayed;
        try
        {
            Enqueue(TransportMessage.ReplayOf(requestId, request));
            if (_isClosed)
            {
                replayed.TrySetException(Lost());
            }

            return await replayed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _pendingReplays.TryRemove(requestId, out _);
        }
    }

    private void Enqueue(TransportMessage message)
    {
        if (!_link.TryEnqueue(message))
        {
            throw Lost();
        }
    }

    #endregion

    #region Receiving

    public void Handle(TransportMessage message)
    {
        switch (message.Opcode)
        {
            case TransportOpcode.Deliver:
                _receiver.Deliver(message.Frame!, message.SubscriptionId);
                break;
            case TransportOpcode.Flushed:
                if (_pendingFlushes.TryGetValue(message.FlushId, out var flushed))
                {
                    flushed.TrySetResult();
                }

                break;
            case TransportOpcode.Replayed:
                if (_pendingReplays.TryGetValue(message.RequestId, out var replayed))
                {
                    replayed.TrySetResult(message.Gaps!);
                }

                break;
            case TransportOpcode.Welcome:
                _welcome.TrySetResult(message.DeadAfter);
                break;
            case TransportOpcode.Rejected:
                _welcome.TrySetException(new BusHandshakeException(message.Reason!));
                break;
            default:
                throw new InvalidDataException($"The router may not send {message.Opcode} messages.");
        }
    }

    public void OnClosed(Exception? failure)
    {
        _isClosed = true;
        _welcome.TrySetException(Lost());
        foreach (var flushed in _pendingFlushes.Values)
        {
            flushed.TrySetException(Lost());
        }

        foreach (var replayed in _pendingReplays.Values)
        {
            replayed.TrySetException(Lost());
        }

        // A refused or unanswered handshake is reported by OpenAsync: only the loss of a welcoming router is.
        if (!_isDisposing && _welcome.Task.IsCompletedSuccessfully)
        {
            _onLost(this, failure);
        }
    }

    #endregion

    public ValueTask DisposeAsync()
    {
        _isDisposing = true;
        return _link.DisposeAsync();
    }

    private BusDisconnectedException Lost()
        => new($"The connection to the bus router on '{_socketPath}' is lost.");
}
