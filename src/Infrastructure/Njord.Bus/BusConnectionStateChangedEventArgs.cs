namespace Njord.Bus;

/// <summary>The connection to the router of the bus changed state.</summary>
public sealed class BusConnectionStateChangedEventArgs : EventArgs
{
    /// <summary>Describes the new state of the connection.</summary>
    public BusConnectionStateChangedEventArgs(BusConnectionState state, string? reason)
    {
        State = state;
        Reason = reason;
    }

    /// <summary>The new state.</summary>
    public BusConnectionState State { get; }

    /// <summary>Why the connection was lost or refused; null once connected or closed.</summary>
    public string? Reason { get; }
}
