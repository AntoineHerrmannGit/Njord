using Njord.Bus.Frames;
using Njord.Bus.Protocol;
using Njord.Bus.Routing;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.InMemory;

/// <summary>
/// A router inside one process: the clients connected to it exchange frames as they would through the router of the
/// Host, serialization included. Used by tests, and inside a process.
/// </summary>
public sealed class InMemoryBusHub : IBusConnector
{
    private readonly RoutingTable _table = new();
    private readonly IClock _clock;

    /// <summary>Creates a router; <paramref name="clock"/> timestamps the replies it sends itself.</summary>
    public InMemoryBusHub(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <inheritdoc/>
    public IBusConnection Connect(IFrameReceiver receiver)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        return new InMemoryConnection(this, receiver);
    }

    internal void Subscribe(IFrameReceiver receiver, SubscriptionRoute route)
        => _table.Add(receiver, route);

    internal void Unsubscribe(IFrameReceiver receiver, long subscriptionId)
        => _table.Remove(receiver, subscriptionId);

    internal void Disconnect(IFrameReceiver receiver)
        => _table.RemoveAll(receiver);

    /// <summary>Routes <paramref name="frame"/>; a command or a request nobody listens to is answered at once.</summary>
    internal void Dispatch(BusFrame frame)
    {
        var delivered = _table.Route(frame);
        var envelope = frame.Envelope;
        var isAsking = envelope.Kind == MessageKind.Command || envelope.Kind == MessageKind.Request;
        if (delivered == 0 && isAsking)
        {
            var failure = new ReplyFailure(ReplyStatus.NoResponder, $"No responder listens to '{envelope.Topic}'.");
            var payload = new byte[BusPayload.GetSize(failure)];
            BusPayload.Write(payload, failure);
            var reply = BusEnvelope.Reply(ReplyFailure.MessageType, envelope.ReplyTo, envelope.MessageId, _clock.Now);
            _table.Route(new BusFrame(reply, payload));
        }
    }
}
