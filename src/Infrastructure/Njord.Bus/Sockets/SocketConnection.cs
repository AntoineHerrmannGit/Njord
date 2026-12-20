using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>
/// The connection of one client to the socket router. Sending only queues: the link writes in the background, in
/// order. Frames delivered by the router reach the client's subscriptions in the order received.
/// </summary>
internal sealed class SocketConnection : IBusConnection, ITransportMessageHandler
{
    private readonly SocketLink _link;
    private readonly IFrameReceiver _receiver;
    private readonly string _socketPath;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<long, TaskCompletionSource> _pendingFlushes = new();
    private readonly TaskCompletionSource<TimeSpan> _welcome = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _lastFlushId;
    private volatile bool _isClosed;
    private volatile bool _isDisposing;

    public SocketConnection(SocketLink link, IFrameReceiver receiver, string socketPath, ILogger logger)
    {
        _link = link;
        _receiver = receiver;
        _socketPath = socketPath;
        _logger = logger;
    }

    public void Start()
        => _link.Start(this);

    /// <summary>
    /// Says hello with the contracts of the process and waits for the router to welcome it, then watches the
    /// liveness of the router.
    /// </summary>
    /// <exception cref="BusHandshakeException">The router refused the process, or did not answer.</exception>
    public async Task GreetAsync(BusCatalogSet catalogs, BusLiveness liveness, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        Enqueue(TransportMessage.Hello(TransportCodec.ProtocolVersion, liveness.DeadAfterFor(Debugger.IsAttached), catalogs));
        TimeSpan routerDeadAfter;
        try
        {
            routerDeadAfter = await _welcome.Task.WaitAsync(liveness.HandshakeTimeout, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new BusHandshakeException($"The socket '{_socketPath}' did not answer the bus handshake within {liveness.HandshakeTimeout}.", exception);
        }

        _link.WatchPeer(liveness.HeartbeatInterval, routerDeadAfter);
    }

    /// <exception cref="IOException">The connection to the router is lost.</exception>
    public ValueTask SendAsync(BusFrame frame, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        cancellationToken.ThrowIfCancellationRequested();
        Enqueue(TransportMessage.Publish(frame));
        return ValueTask.CompletedTask;
    }

    /// <exception cref="IOException">The connection to the router is lost.</exception>
    public void Subscribe(SubscriptionRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        Enqueue(TransportMessage.Subscribe(route));
    }

    /// <summary>Withdraws a subscription; nothing to do once the connection is lost, the router forgot it.</summary>
    public void Unsubscribe(long subscriptionId)
        => _link.TryEnqueue(TransportMessage.Unsubscribe(subscriptionId));

    /// <exception cref="IOException">The connection to the router is lost.</exception>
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

        // A refused or unanswered handshake is reported by GreetAsync: only the loss of a welcoming router is logged.
        if (!_isDisposing && _welcome.Task.IsCompletedSuccessfully)
        {
            SocketBusLog.RouterLost(_logger, _socketPath, failure);
        }

        foreach (var flushed in _pendingFlushes.Values)
        {
            flushed.TrySetException(Lost());
        }
    }

    public ValueTask DisposeAsync()
    {
        _isDisposing = true;
        return _link.DisposeAsync();
    }

    private void Enqueue(TransportMessage message)
    {
        if (!_link.TryEnqueue(message))
        {
            throw Lost();
        }
    }

    private IOException Lost()
        => new($"The connection to the bus router on '{_socketPath}' is closed.");
}
