using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>
/// One client connected to the socket router. Its first message must be a hello, within the handshake timeout, whose
/// contracts match the router's; once welcomed, the link watches the client's liveness, and the session routes what
/// the client sends, applies its subscriptions, and queues the frames routed to it. Never blocks the client that sent
/// a frame: delivery only queues it on this client's link, and a client whose queue reaches its bound reads too
/// slowly: it is disconnected, to reconnect and catch up, rather than slowing the others or filling the memory.
/// </summary>
internal sealed class RouterSession : IFrameReceiver, ITransportMessageHandler, IAsyncDisposable
{
    private const int Greeting = 0;
    private const int Welcomed = 1;
    private const int Refused = 2;

    private readonly SocketLink _link;
    private readonly BusRouter _router;
    private readonly BusCatalogSet _catalogs;
    private readonly BusLiveness _liveness;
    private readonly TimeProvider _timeProvider;
    private readonly Action<RouterSession> _onClosed;
    private readonly ILogger _logger;
    private ITimer? _helloDeadline;
    private int _state = Greeting;
    private int _isTooSlow;

    public RouterSession(
        long number, SocketLink link, BusRouter router, BusCatalogSet catalogs, BusLiveness liveness, TimeProvider timeProvider,
        Action<RouterSession> onClosed, ILogger logger)
    {
        Number = number;
        _link = link;
        _router = router;
        _catalogs = catalogs;
        _liveness = liveness;
        _timeProvider = timeProvider;
        _onClosed = onClosed;
        _logger = logger;
    }

    /// <summary>Number of the client, in the order of connection, for the logs.</summary>
    public long Number { get; }

    #region Handshake

    /// <summary>Starts reading the client, which has the handshake timeout to say hello.</summary>
    public void Start()
    {
        _helloDeadline = _timeProvider.CreateTimer(_ => OnHelloDeadline(), null, _liveness.HandshakeTimeout, Timeout.InfiniteTimeSpan);
        _link.Start(this);
    }

    /// <summary>Welcomes a client whose protocol and contracts are the router's, refuses any other.</summary>
    private void Greet(TransportMessage message)
    {
        if (message.Opcode != TransportOpcode.Hello)
        {
            throw new InvalidDataException($"A client must start with {TransportOpcode.Hello}, not {message.Opcode}.");
        }

        var reason = message.ProtocolVersion == TransportCodec.ProtocolVersion
            ? _catalogs.DescribeDifferences(message.Catalogs!)
            : $"The process speaks version {message.ProtocolVersion} of the bus socket protocol, the router version {TransportCodec.ProtocolVersion}.";
        if (reason != null)
        {
            if (Interlocked.CompareExchange(ref _state, Refused, Greeting) == Greeting)
            {
                SocketBusLog.ClientRejected(_logger, Number, reason);
                _link.TryEnqueue(TransportMessage.Rejected(reason));
                CloseLater();
            }

            return;
        }

        if (Interlocked.CompareExchange(ref _state, Welcomed, Greeting) != Greeting)
        {
            // The hello came after the deadline: the session is already closing.
            return;
        }

        // Watching starts before the welcome leaves: once welcomed, the client is already watched.
        _helloDeadline?.Dispose();
        _link.WatchPeer(_liveness.HeartbeatInterval, message.DeadAfter);
        _link.TryEnqueue(TransportMessage.Welcome(_liveness.DeadAfterFor(Debugger.IsAttached)));
    }

    private void OnHelloDeadline()
    {
        if (Interlocked.CompareExchange(ref _state, Refused, Greeting) == Greeting)
        {
            SocketBusLog.ClientSilent(_logger, Number, _liveness.HandshakeTimeout);
            CloseLater();
        }
    }

    #endregion

    #region Routing

    public void Deliver(BusFrame frame, long subscriptionId)
    {
        if (_link.TryEnqueueWithinBound(TransportMessage.Deliver(subscriptionId, frame)) == EnqueueOutcome.Full)
        {
            DisconnectTooSlow();
        }
    }

    /// <summary>The client does not read what is routed to it fast enough: closed at once, its queue dropped.</summary>
    private void DisconnectTooSlow()
    {
        if (Interlocked.Exchange(ref _isTooSlow, 1) == 1)
        {
            return;
        }

        var (bytes, messages) = _link.Queued;
        SocketBusLog.ClientTooSlow(_logger, Number, messages, bytes);
        _link.Abort(new IOException($"Bus client {Number} reads too slowly: {messages} messages and {bytes} bytes waiting."));
    }

    public void Handle(TransportMessage message)
    {
        var state = Volatile.Read(ref _state);
        if (state == Refused)
        {
            // Refused: what the client still sends before the link closes is ignored.
            return;
        }

        if (state == Greeting)
        {
            Greet(message);
            return;
        }

        switch (message.Opcode)
        {
            case TransportOpcode.Publish:
                _router.Dispatch(message.Frame!);
                break;
            case TransportOpcode.Subscribe:
                _router.Subscribe(this, message.Route!);
                break;
            case TransportOpcode.Unsubscribe:
                _router.Unsubscribe(this, message.SubscriptionId);
                break;
            case TransportOpcode.Flush:
                _link.TryEnqueue(TransportMessage.Flushed(message.FlushId));
                break;
            case TransportOpcode.Replay:
                // Collected now, in the order of what the client sent: its subscription is already declared.
                var outcome = _router.Replay(this, message.Replay!);
                _ = SendReplayedAsync(message.RequestId, message.Replay!.SubscriptionId, outcome);
                break;
            default:
                throw new InvalidDataException($"A client may not send {message.Opcode} messages.");
        }
    }

    #endregion

    #region Replay

    /// <summary>
    /// Sends the replayed events, waiting for room in the queue rather than disconnecting the client, then the gaps.
    /// Runs aside: the client's other messages go on being read meanwhile.
    /// </summary>
    private async Task SendReplayedAsync(long requestId, long subscriptionId, ReplayOutcome outcome)
    {
        foreach (var frame in outcome.Frames)
        {
            if (!await _link.EnqueueReplayedAsync(TransportMessage.Deliver(subscriptionId, frame), CancellationToken.None).ConfigureAwait(false))
            {
                // Closed: the client asks again once reconnected.
                return;
            }
        }

        if (_link.TryEnqueue(TransportMessage.Replayed(requestId, outcome.Gaps)))
        {
            SocketBusLog.Replayed(_logger, Number, outcome.Frames.Count, outcome.Gaps.Count);
        }
    }

    #endregion

    #region Disconnection

    /// <summary>Forgets the subscriptions of the client, then hands the session back to the router for release.</summary>
    public void OnClosed(Exception? failure)
    {
        _helloDeadline?.Dispose();
        _router.Disconnect(this);
        if (failure == null)
        {
            SocketBusLog.ClientDisconnected(_logger, Number);
        }
        else
        {
            SocketBusLog.ClientFailed(_logger, Number, failure);
        }

        _onClosed(this);
    }

    public ValueTask DisposeAsync()
    {
        _helloDeadline?.Dispose();
        return _link.DisposeAsync();
    }

    /// <summary>Closes the link without blocking the caller: what is queued, a refusal for instance, is sent first.</summary>
    private void CloseLater()
        => _ = Task.Run(async () => await _link.DisposeAsync().ConfigureAwait(false));

    #endregion
}
