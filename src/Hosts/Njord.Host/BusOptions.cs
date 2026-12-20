using Njord.Bus.Sockets;

namespace Njord.Host;

/// <summary>Settings of the bus router, section <c>Njord:Bus</c> of the configuration.</summary>
public sealed class BusOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string Section = "Njord:Bus";

    /// <summary>Path of the socket of the router; empty for the default path (<c>BusSocketPath.Default</c>).</summary>
    public string? SocketPath { get; set; }

    /// <summary>Silence after which an end of a connection sends a heartbeat; empty for the default.</summary>
    public TimeSpan? HeartbeatInterval { get; set; }

    /// <summary>Silence after which a process is considered dead; empty for the default.</summary>
    public TimeSpan? DeadAfter { get; set; }

    /// <summary>Silence after which a process debugged since its connection is considered dead; empty for the default.</summary>
    public TimeSpan? DeadAfterUnderDebugger { get; set; }

    /// <summary>Longest wait for the handshake of a new connection; empty for the default.</summary>
    public TimeSpan? HandshakeTimeout { get; set; }

    /// <summary>Most bytes waiting to be sent to one process before it is disconnected as too slow; empty for the default.</summary>
    public long? MaximumQueueBytes { get; set; }

    /// <summary>Most messages waiting to be sent to one process before it is disconnected as too slow; empty for the default.</summary>
    public int? MaximumQueueMessages { get; set; }

    /// <summary>The settings of the router, defaults filled in for what is not configured.</summary>
    public SocketBusSettings ToSettings()
    {
        var liveness = BusLiveness.Default;
        var limits = BusQueueLimits.Default;
        return new SocketBusSettings
        {
            Liveness = new BusLiveness
            {
                HeartbeatInterval = HeartbeatInterval ?? liveness.HeartbeatInterval,
                DeadAfter = DeadAfter ?? liveness.DeadAfter,
                DeadAfterUnderDebugger = DeadAfterUnderDebugger ?? liveness.DeadAfterUnderDebugger,
                HandshakeTimeout = HandshakeTimeout ?? liveness.HandshakeTimeout,
            },
            QueueLimits = new BusQueueLimits
            {
                MaximumBytes = MaximumQueueBytes ?? limits.MaximumBytes,
                MaximumMessages = MaximumQueueMessages ?? limits.MaximumMessages,
            },
        };
    }
}
