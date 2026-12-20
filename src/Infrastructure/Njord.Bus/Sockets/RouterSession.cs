using Microsoft.Extensions.Logging;
using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>
/// One client connected to the socket router. Its first message must be a hello whose contracts match the router's;
/// once welcomed, the session routes what the client sends, applies its subscriptions, and queues the frames routed to
/// it. Never blocks the client that sent a frame: delivery only queues it on this client's link.
/// </summary>
internal sealed class RouterSession : IFrameReceiver, ITransportMessageHandler, IAsyncDisposable
{
    private readonly SocketLink _link;
    private readonly BusRouter _router;
    private readonly BusCatalogSet _catalogs;
    private readonly Action<RouterSession> _onClosed;
    private readonly ILogger _logger;
    private bool _isWelcomed;
    private bool _isRejected;

    public RouterSession(long number, SocketLink link, BusRouter router, BusCatalogSet catalogs, Action<RouterSession> onClosed, ILogger logger)
    {
        Number = number;
        _link = link;
        _router = router;
        _catalogs = catalogs;
        _onClosed = onClosed;
        _logger = logger;
    }

    /// <summary>Number of the client, in the order of connection, for the logs.</summary>
    public long Number { get; }

    public void Start()
        => _link.Start(this);

    public void Deliver(BusFrame frame, long subscriptionId)
        => _link.TryEnqueue(TransportMessage.Deliver(subscriptionId, frame));

    public void Handle(TransportMessage message)
    {
        if (_isRejected)
        {
            // Refused: what the client still sends before the link closes is ignored.
            return;
        }

        if (!_isWelcomed)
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
            default:
                throw new InvalidDataException($"A client may not send {message.Opcode} messages.");
        }
    }

    /// <summary>Forgets the subscriptions of the client, then hands the session back to the router for release.</summary>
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
            _isRejected = true;
            SocketBusLog.ClientRejected(_logger, Number, reason);
            _link.TryEnqueue(TransportMessage.Rejected(reason));
            _ = Task.Run(async () => await _link.DisposeAsync().ConfigureAwait(false));
            return;
        }

        _isWelcomed = true;
        _link.TryEnqueue(TransportMessage.Welcome());
    }

    public void OnClosed(Exception? failure)
    {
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
        => _link.DisposeAsync();
}
