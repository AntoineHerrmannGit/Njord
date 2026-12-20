namespace Njord.Host;

/// <summary>Settings of the bus router, section <c>Njord:Bus</c> of the configuration.</summary>
public sealed class BusOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string Section = "Njord:Bus";

    /// <summary>Path of the socket of the router; empty for the default path (<c>BusSocketPath.Default</c>).</summary>
    public string? SocketPath { get; set; }
}
