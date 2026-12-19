namespace Njord.Domain.Time;

/// <summary>
/// Source of the current time (ADR-010): real in live trading, simulated in replay. Business code never reads the
/// system clock; it receives an <see cref="IClock"/> by constructor.
/// </summary>
/// <remarks>
/// Implementations used on the hot path must not allocate, lock or throw. In the event pipeline, the clock is read
/// once per event, at ingress, and handlers use the event timestamp.
/// </remarks>
public interface IClock
{
    /// <summary>The current instant, in nanoseconds UTC.</summary>
    Timestamp Now { get; }
}
