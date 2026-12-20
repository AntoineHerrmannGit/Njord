using Microsoft.Extensions.Logging;
using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>
/// One client connected to the socket router: routes what it sends, applies its subscriptions, and queues the frames
/// routed to it. Never blocks the client that sent a frame: delivery only queues it on this client's link.
/// </summary>
internal sealed class RouterSession : IFrameReceiver, ITransportMessageHandler, IAsyncDisposable
{
    private readonly SocketLink _link;
    private readonly BusRouter _router;
    private readonly Action<RouterSession> _onClosed;
    private readonly ILogger _logger;

    public RouterSession(long number, SocketLink link, BusRouter router, Action<RouterSession> onClosed, ILogger logger)
    {
        Number = number;
        _link = link;
        _router = router;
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
