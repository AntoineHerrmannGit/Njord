using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>A message on a bus socket: a frame to route or delivered, or a control message of the connection.</summary>
public readonly record struct TransportMessage
{
    /// <summary>What the message carries.</summary>
    public TransportOpcode Opcode { get; private init; }

    /// <summary>The subscription a frame is delivered to, or withdrawn; zero otherwise.</summary>
    public long SubscriptionId { get; private init; }

    /// <summary>The identifier of a flush and of its answer; zero otherwise.</summary>
    public long FlushId { get; private init; }

    /// <summary>The frame published or delivered; null for control messages.</summary>
    public BusFrame? Frame { get; private init; }

    /// <summary>The new subscription; null otherwise.</summary>
    public SubscriptionRoute? Route { get; private init; }

    /// <summary>The version of the socket protocol of a client saying hello; zero otherwise.</summary>
    public ushort ProtocolVersion { get; private init; }

    /// <summary>
    /// The silence after which the sender of a hello or a welcome asks to be considered dead; zero otherwise.
    /// </summary>
    public TimeSpan DeadAfter { get; private init; }

    /// <summary>The contracts of a client saying hello; null otherwise, and for a hello of another protocol version.</summary>
    public BusCatalogSet? Catalogs { get; private init; }

    /// <summary>Why the router refuses a connection; null otherwise.</summary>
    public string? Reason { get; private init; }

    /// <summary>The identifier of a replay request and of its answer; zero otherwise.</summary>
    public long RequestId { get; private init; }

    /// <summary>What a client asks to be replayed; null otherwise.</summary>
    public ReplayRequest? Replay { get; private init; }

    /// <summary>The events gone for good, in the answer to a replay request; null otherwise.</summary>
    public IReadOnlyList<BusGap>? Gaps { get; private init; }

    /// <summary>A frame sent by a client to the router.</summary>
    public static TransportMessage Publish(BusFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return new TransportMessage { Opcode = TransportOpcode.Publish, Frame = frame };
    }

    /// <summary>A frame the router delivers to the subscription <paramref name="subscriptionId"/> of a client.</summary>
    public static TransportMessage Deliver(long subscriptionId, BusFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return new TransportMessage { Opcode = TransportOpcode.Deliver, SubscriptionId = subscriptionId, Frame = frame };
    }

    /// <summary>A subscription a client declares.</summary>
    public static TransportMessage Subscribe(SubscriptionRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return new TransportMessage { Opcode = TransportOpcode.Subscribe, SubscriptionId = route.Id, Route = route };
    }

    /// <summary>A subscription a client withdraws.</summary>
    public static TransportMessage Unsubscribe(long subscriptionId)
        => new() { Opcode = TransportOpcode.Unsubscribe, SubscriptionId = subscriptionId };

    /// <summary>A client asks to be told once the router has processed everything it sent before.</summary>
    public static TransportMessage Flush(long flushId)
        => new() { Opcode = TransportOpcode.Flush, FlushId = flushId };

    /// <summary>The router answers the flush <paramref name="flushId"/>.</summary>
    public static TransportMessage Flushed(long flushId)
        => new() { Opcode = TransportOpcode.Flushed, FlushId = flushId };

    /// <summary>
    /// A client opens its connection with its protocol version, the silence after which it asks to be considered
    /// dead, and its contracts.
    /// </summary>
    public static TransportMessage Hello(ushort protocolVersion, TimeSpan deadAfter, BusCatalogSet catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        return new TransportMessage { Opcode = TransportOpcode.Hello, ProtocolVersion = protocolVersion, DeadAfter = deadAfter, Catalogs = catalogs };
    }

    /// <summary>A hello in another version of the protocol: only its version can be read, the rest is ignored.</summary>
    public static TransportMessage HelloOfOtherVersion(ushort protocolVersion)
        => new() { Opcode = TransportOpcode.Hello, ProtocolVersion = protocolVersion };

    /// <summary>The router accepts the connection, with the silence after which it asks to be considered dead.</summary>
    public static TransportMessage Welcome(TimeSpan deadAfter)
        => new() { Opcode = TransportOpcode.Welcome, DeadAfter = deadAfter };

    /// <summary>The sender is alive and had nothing else to send.</summary>
    public static TransportMessage Heartbeat()
        => new() { Opcode = TransportOpcode.Heartbeat };

    /// <summary>A client asks again for the events one of its subscriptions missed.</summary>
    public static TransportMessage ReplayOf(long requestId, ReplayRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new TransportMessage { Opcode = TransportOpcode.Replay, RequestId = requestId, Replay = request };
    }

    /// <summary>
    /// The router delivered the events of the replay request <paramref name="requestId"/> it still had; the others
    /// are <paramref name="gaps"/>.
    /// </summary>
    public static TransportMessage Replayed(long requestId, IReadOnlyList<BusGap> gaps)
    {
        ArgumentNullException.ThrowIfNull(gaps);
        return new TransportMessage { Opcode = TransportOpcode.Replayed, RequestId = requestId, Gaps = gaps };
    }

    /// <summary>The router refuses the connection.</summary>
    public static TransportMessage Rejected(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        return new TransportMessage { Opcode = TransportOpcode.Rejected, Reason = reason };
    }
}
