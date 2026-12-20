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

    /// <summary>The liveness settings, defaults filled in for what is not configured.</summary>
    public BusLiveness ToLiveness()
    {
        var defaults = BusLiveness.Default;
        return new BusLiveness
        {
            HeartbeatInterval = HeartbeatInterval ?? defaults.HeartbeatInterval,
            DeadAfter = DeadAfter ?? defaults.DeadAfter,
            DeadAfterUnderDebugger = DeadAfterUnderDebugger ?? defaults.DeadAfterUnderDebugger,
            HandshakeTimeout = HandshakeTimeout ?? defaults.HandshakeTimeout,
        };
    }
}
