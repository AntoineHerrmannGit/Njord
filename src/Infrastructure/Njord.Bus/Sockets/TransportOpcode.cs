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
}
