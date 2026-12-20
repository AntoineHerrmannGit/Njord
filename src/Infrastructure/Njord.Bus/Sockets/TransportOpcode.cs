namespace Njord.Bus.Sockets;

/// <summary>What a message on a bus socket carries: its first byte (docs/04-protocole-bus.md §9).</summary>
public enum TransportOpcode : byte
{
    /// <summary>Client to router: a frame to route.</summary>
    Publish = 1,

    /// <summary>Router to client: a frame for one of its subscriptions.</summary>
    Deliver = 2,

    /// <summary>Client to router: a new subscription.</summary>
    Subscribe = 3,

    /// <summary>Client to router: a subscription withdrawn.</summary>
    Unsubscribe = 4,

    /// <summary>Client to router: asks to be told once everything sent before is processed.</summary>
    Flush = 5,

    /// <summary>Router to client: everything sent before the flush of the same identifier is processed.</summary>
    Flushed = 6,

    /// <summary>Client to router: the first message of a connection, with the protocol version and the contracts.</summary>
    Hello = 7,

    /// <summary>Router to client: the connection is accepted.</summary>
    Welcome = 8,

    /// <summary>Router to client: the connection is refused, with the reason; the router then closes it.</summary>
    Rejected = 9,

    /// <summary>Either way: the sender is alive and had nothing else to send. Consumed by the link itself.</summary>
    Heartbeat = 10,

    /// <summary>Client to router: asks again for the events one of its subscriptions missed (docs/04-protocole-bus.md §9.9).</summary>
    Replay = 11,

    /// <summary>Router to client: the events asked for are delivered; lists those gone for good.</summary>
    Replayed = 12,
}
