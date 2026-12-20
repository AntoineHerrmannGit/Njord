using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>The settings of the bus over its Unix socket, for the router and for its clients.</summary>
public sealed record SocketBusSettings
{
    /// <summary>The settings of an installation that changed none.</summary>
    public static SocketBusSettings Default { get; } = new();

    /// <summary>Heartbeats, and delays after which a process is considered dead.</summary>
    public BusLiveness Liveness { get; init; } = BusLiveness.Default;

    /// <summary>How often a client retries to reach the router; unused by the router.</summary>
    public BusReconnection Reconnection { get; init; } = BusReconnection.Default;

    /// <summary>Bounds of the send queue of each connection.</summary>
    public BusQueueLimits QueueLimits { get; init; } = BusQueueLimits.Default;

    /// <summary>Bounds of the replay buffer of the router; unused by the clients.</summary>
    public BusReplayLimits Replay { get; init; } = BusReplayLimits.Default;

    /// <summary>Checks every group of settings.</summary>
    /// <exception cref="ArgumentException">A group holds inconsistent values.</exception>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Liveness);
        ArgumentNullException.ThrowIfNull(Reconnection);
        ArgumentNullException.ThrowIfNull(QueueLimits);
        ArgumentNullException.ThrowIfNull(Replay);
        Liveness.Validate();
        Reconnection.Validate();
        QueueLimits.Validate();
        Replay.Validate();
    }
}
