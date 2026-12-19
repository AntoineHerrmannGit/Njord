namespace Njord.Domain.Time;

/// <summary>
/// Simulated clock for replay and backtest: time only moves when events are replayed, so runs are deterministic.
/// </summary>
/// <remarks>
/// Not thread-safe by design: replay runs the handlers sequentially on a single thread (architecture §4).
/// </remarks>
public sealed class ReplayClock : IClock
{
    private long _nowNanoseconds;

    /// <summary>Creates a clock showing <paramref name="start"/>.</summary>
    public ReplayClock(Timestamp start)
        => _nowNanoseconds = start.Nanoseconds;

    /// <inheritdoc />
    public Timestamp Now
        => new(_nowNanoseconds);

    /// <summary>
    /// Moves the clock to <paramref name="time"/>. Time never goes back: an earlier time is refused, without throwing,
    /// and the clock keeps its current value.
    /// </summary>
    /// <returns>True if the clock now shows <paramref name="time"/>; false if <paramref name="time"/> is earlier than now.</returns>
    public bool TryAdvanceTo(Timestamp time)
    {
        if (time.Nanoseconds < _nowNanoseconds)
        {
            return false;
        }

        _nowNanoseconds = time.Nanoseconds;
        return true;
    }
}
