namespace Njord.Domain.Time;

/// <summary>
/// A signed duration in nanoseconds, the companion of <see cref="Timestamp"/> (ADR-010). Arithmetic is unchecked:
/// it never throws, so it is safe on the hot path; 64 bits cover about ±292 years.
/// </summary>
/// <param name="Nanoseconds">Length of the duration in nanoseconds; negative when going back in time.</param>
public readonly record struct TimeSpanNs(long Nanoseconds) : IComparable<TimeSpanNs>
{
    private const long NanosecondsPerMicrosecond = 1_000;
    private const long NanosecondsPerMillisecond = 1_000_000;
    private const long NanosecondsPerSecond = 1_000_000_000;

    /// <summary>The empty duration.</summary>
    public static TimeSpanNs Zero
        => default;

    /// <summary>Creates a duration from a number of microseconds.</summary>
    public static TimeSpanNs FromMicroseconds(long microseconds)
        => new(microseconds * NanosecondsPerMicrosecond);

    /// <summary>Creates a duration from a number of milliseconds.</summary>
    public static TimeSpanNs FromMilliseconds(long milliseconds)
        => new(milliseconds * NanosecondsPerMillisecond);

    /// <summary>Creates a duration from a number of seconds.</summary>
    public static TimeSpanNs FromSeconds(long seconds)
        => new(seconds * NanosecondsPerSecond);

    /// <summary>Sum of two durations.</summary>
    public static TimeSpanNs operator +(TimeSpanNs left, TimeSpanNs right)
        => new(left.Nanoseconds + right.Nanoseconds);

    /// <summary>Difference of two durations.</summary>
    public static TimeSpanNs operator -(TimeSpanNs left, TimeSpanNs right)
        => new(left.Nanoseconds - right.Nanoseconds);

    /// <summary>The same duration, in the opposite direction.</summary>
    public static TimeSpanNs operator -(TimeSpanNs duration)
        => new(-duration.Nanoseconds);

    /// <summary>True when <paramref name="left"/> is shorter than <paramref name="right"/>.</summary>
    public static bool operator <(TimeSpanNs left, TimeSpanNs right)
        => left.Nanoseconds < right.Nanoseconds;

    /// <summary>True when <paramref name="left"/> is longer than <paramref name="right"/>.</summary>
    public static bool operator >(TimeSpanNs left, TimeSpanNs right)
        => left.Nanoseconds > right.Nanoseconds;

    /// <summary>True when <paramref name="left"/> is not longer than <paramref name="right"/>.</summary>
    public static bool operator <=(TimeSpanNs left, TimeSpanNs right)
        => left.Nanoseconds <= right.Nanoseconds;

    /// <summary>True when <paramref name="left"/> is not shorter than <paramref name="right"/>.</summary>
    public static bool operator >=(TimeSpanNs left, TimeSpanNs right)
        => left.Nanoseconds >= right.Nanoseconds;

    /// <inheritdoc />
    public int CompareTo(TimeSpanNs other)
        => Nanoseconds.CompareTo(other.Nanoseconds);

    /// <summary>Converts to a <see cref="TimeSpan"/>, truncated to its 100 ns resolution. For display and boundaries only.</summary>
    public TimeSpan ToTimeSpan()
        => TimeSpan.FromTicks(Nanoseconds / Timestamp.NanosecondsPerTick);

    /// <summary>Duration in nanoseconds followed by <c>ns</c>, e.g. <c>1500ns</c>.</summary>
    public override string ToString()
        => $"{Nanoseconds}ns";
}
