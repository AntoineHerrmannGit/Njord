using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>A message on a bus socket: a frame to route or delivered, or a control message of the connection.</summary>
public readonly record struct TransportMessage
{
    private TransportMessage(TransportOpcode opcode, long subscriptionId, long flushId, BusFrame? frame, SubscriptionRoute? route)
    {
        Opcode = opcode;
        SubscriptionId = subscriptionId;
        FlushId = flushId;
        Frame = frame;
        Route = route;
    }

    /// <summary>What the message carries.</summary>
    public TransportOpcode Opcode { get; }

    /// <summary>The subscription a frame is delivered to, or withdrawn; zero otherwise.</summary>
    public long SubscriptionId { get; }

    /// <summary>The identifier of a flush and of its answer; zero otherwise.</summary>
    public long FlushId { get; }

    /// <summary>The frame published or delivered; null for control messages.</summary>
    public BusFrame? Frame { get; }

    /// <summary>The new subscription; null otherwise.</summary>
    public SubscriptionRoute? Route { get; }

    /// <summary>A frame sent by a client to the router.</summary>
    public static TransportMessage Publish(BusFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return new TransportMessage(TransportOpcode.Publish, 0, 0, frame, null);
    }

    /// <summary>A frame the router delivers to the subscription <paramref name="subscriptionId"/> of a client.</summary>
    public static TransportMessage Deliver(long subscriptionId, BusFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return new TransportMessage(TransportOpcode.Deliver, subscriptionId, 0, frame, null);
    }

    /// <summary>A subscription a client declares.</summary>
    public static TransportMessage Subscribe(SubscriptionRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return new TransportMessage(TransportOpcode.Subscribe, route.Id, 0, null, route);
    }

    /// <summary>A subscription a client withdraws.</summary>
    public static TransportMessage Unsubscribe(long subscriptionId)
        => new(TransportOpcode.Unsubscribe, subscriptionId, 0, null, null);

    /// <summary>A client asks to be told once the router has processed everything it sent before.</summary>
    public static TransportMessage Flush(long flushId)
        => new(TransportOpcode.Flush, 0, flushId, null, null);

    /// <summary>The router answers the flush <paramref name="flushId"/>.</summary>
    public static TransportMessage Flushed(long flushId)
        => new(TransportOpcode.Flushed, 0, flushId, null, null);
}
