using System.Globalization;

namespace Njord.Domain.Time;

/// <summary>
/// An instant, as nanoseconds since the Unix epoch, UTC (ADR-010). 64 bits cover the years 1677 to 2262.
/// Comparison and arithmetic never throw and never allocate, so they are safe on the hot path; conversions to and
/// from <see cref="DateTime"/> are for boundaries only (display, import).
/// </summary>
/// <param name="Nanoseconds">Nanoseconds elapsed since 1970-01-01T00:00:00Z; negative before.</param>
public readonly record struct Timestamp(long Nanoseconds) : IComparable<Timestamp>
{
    /// <summary>Nanoseconds in one <see cref="DateTime"/> tick.</summary>
    internal const long NanosecondsPerTick = 100;

    /// <summary>1970-01-01T00:00:00Z.</summary>
    public static Timestamp UnixEpoch
        => default;

    /// <summary>Earliest representable instant (1677-09-21).</summary>
    public static Timestamp MinValue
        => new(long.MinValue);

    /// <summary>Latest representable instant (2262-04-11).</summary>
    public static Timestamp MaxValue
        => new(long.MaxValue);

    #region Arithmetic

    /// <summary>The instant <paramref name="duration"/> after <paramref name="time"/>.</summary>
    public static Timestamp operator +(Timestamp time, TimeSpanNs duration)
        => new(time.Nanoseconds + duration.Nanoseconds);

    /// <summary>The instant <paramref name="duration"/> before <paramref name="time"/>.</summary>
    public static Timestamp operator -(Timestamp time, TimeSpanNs duration)
        => new(time.Nanoseconds - duration.Nanoseconds);

    /// <summary>The duration elapsed from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public static TimeSpanNs operator -(Timestamp end, Timestamp start)
        => new(end.Nanoseconds - start.Nanoseconds);

    #endregion

    #region Ordering

    /// <summary>True when <paramref name="left"/> is before <paramref name="right"/>.</summary>
    public static bool operator <(Timestamp left, Timestamp right)
        => left.Nanoseconds < right.Nanoseconds;

    /// <summary>True when <paramref name="left"/> is after <paramref name="right"/>.</summary>
    public static bool operator >(Timestamp left, Timestamp right)
        => left.Nanoseconds > right.Nanoseconds;

    /// <summary>True when <paramref name="left"/> is not after <paramref name="right"/>.</summary>
    public static bool operator <=(Timestamp left, Timestamp right)
        => left.Nanoseconds <= right.Nanoseconds;

    /// <summary>True when <paramref name="left"/> is not before <paramref name="right"/>.</summary>
    public static bool operator >=(Timestamp left, Timestamp right)
        => left.Nanoseconds >= right.Nanoseconds;

    /// <inheritdoc />
    public int CompareTo(Timestamp other)
        => Nanoseconds.CompareTo(other.Nanoseconds);

    #endregion

    #region Boundary conversions

    /// <summary>Converts a UTC <see cref="DateTime"/>; its resolution is 100 ns.</summary>
    /// <exception cref="ArgumentException"><paramref name="utc"/> is not of kind <see cref="DateTimeKind.Utc"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="utc"/> is outside the years 1677 to 2262.</exception>
    public static Timestamp FromDateTime(DateTime utc)
    {
        if (utc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException($"Expected a UTC date, got kind {utc.Kind}.", nameof(utc));
        }

        var ticks = (utc - DateTime.UnixEpoch).Ticks;
        if (ticks < long.MinValue / NanosecondsPerTick || ticks > long.MaxValue / NanosecondsPerTick)
        {
            throw new ArgumentOutOfRangeException(nameof(utc), utc, "Date outside the range of a nanosecond timestamp.");
        }

        return new(ticks * NanosecondsPerTick);
    }

    /// <summary>Converts to a UTC <see cref="DateTime"/>, rounded down to its 100 ns resolution.</summary>
    public DateTime ToDateTime()
        => DateTime.UnixEpoch.AddTicks(FloorTicks());

    /// <summary>ISO 8601 with nine fractional digits, e.g. <c>2026-12-19T09:30:00.000000123Z</c>.</summary>
    public override string ToString()
    {
        var ticks = FloorTicks();
        var subTickNanoseconds = Nanoseconds - (ticks * NanosecondsPerTick);
        var date = DateTime.UnixEpoch.AddTicks(ticks);
        return string.Create(CultureInfo.InvariantCulture, $"{date:yyyy-MM-ddTHH:mm:ss.fffffff}{subTickNanoseconds:00}Z");
    }

    private long FloorTicks()
        => Math.DivRem(Nanoseconds, NanosecondsPerTick, out var remainder) - (remainder < 0 ? 1 : 0);

    #endregion
}
