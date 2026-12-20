namespace Njord.Bus.Delivery;

/// <summary>
/// What a subscription does with the events it missed, seen as a jump in the sequence numbers of a producer on a
/// topic, or after a reconnection (docs/04-protocole-bus.md §9.9).
/// </summary>
public enum CatchUpStrategy
{
    /// <summary>
    /// Asks the router again for the missing events, and holds the later events of that producer on that topic until
    /// they arrive, so that the handler sees them in order. What the router no longer has is reported as a gap.
    /// </summary>
    Replay = 1,

    /// <summary>Reports the gap at once, without asking the router, and goes on: for services that always reload a snapshot.</summary>
    ReportOnly = 2,

    /// <summary>Ignores gaps: for consumers that only show the latest value, a screen of quotes for instance.</summary>
    Ignore = 3,
}
