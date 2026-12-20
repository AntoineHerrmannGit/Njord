namespace Njord.Bus;

/// <summary>Where the connection of a process to the router of the bus stands.</summary>
public enum BusConnectionState
{
    /// <summary>Connected: messages are sent and received.</summary>
    Connected = 1,

    /// <summary>
    /// The router is lost, or not started yet: the connection retries on its own. Sending fails at once with a
    /// <see cref="BusDisconnectedException"/>; subscriptions are kept and declared again once reconnected.
    /// </summary>
    Reconnecting = 2,

    /// <summary>
    /// The router refused the process at reconnection, its contracts having changed: the connection no longer
    /// retries, only a restart of the process in the right version can join the bus again.
    /// </summary>
    Refused = 3,

    /// <summary>The process closed its connection.</summary>
    Closed = 4,
}
