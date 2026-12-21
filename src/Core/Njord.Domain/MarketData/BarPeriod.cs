using Njord.Domain.Time;

namespace Njord.Domain.MarketData;

/// <summary>
/// The length of a time bar, from one second to one day. It divides a day evenly, so bars line up on midnight UTC and
/// a bar never straddles two days of history.
/// </summary>
public readonly record struct BarPeriod
{
    private static readonly TimeSpanNs _oneSecond = TimeSpanNs.FromSeconds(1);
    private static readonly TimeSpanNs _oneDay = TimeSpanNs.FromSeconds(86_400);

    /// <summary>Creates a period.</summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="length"/> is not a whole number of seconds, is outside one second to one day, or does not divide
    /// a day evenly.
    /// </exception>
    public BarPeriod(TimeSpanNs length)
    {
        var isWholeSeconds = length.Nanoseconds % _oneSecond.Nanoseconds == 0;
        var isInRange = length >= _oneSecond && length <= _oneDay;
        if (!isWholeSeconds || !isInRange || _oneDay.Nanoseconds % length.Nanoseconds != 0)
        {
            throw new ArgumentException(
                $"A bar lasts a whole number of seconds, from 1 s to 1 day, dividing a day evenly (got {length}).",
                nameof(length));
        }

        Length = length;
    }

    /// <summary>One minute.</summary>
    public static BarPeriod OneMinute
        => new(TimeSpanNs.FromSeconds(60));

    /// <summary>One hour.</summary>
    public static BarPeriod OneHour
        => new(TimeSpanNs.FromSeconds(3_600));

    /// <summary>One day, from midnight to midnight UTC.</summary>
    public static BarPeriod OneDay
        => new(_oneDay);

    /// <summary>Length of a bar.</summary>
    public TimeSpanNs Length { get; }

    /// <summary>
    /// Short name in the largest whole unit, e.g. <c>30s</c>, <c>5m</c>, <c>1h</c>, <c>1d</c>; used in the names of
    /// series and files.
    /// </summary>
    public override string ToString()
    {
        var seconds = Length.Nanoseconds / _oneSecond.Nanoseconds;
        if (seconds == 86_400)
        {
            return "1d";
        }

        if (seconds % 3_600 == 0)
        {
            return $"{seconds / 3_600}h";
        }

        if (seconds % 60 == 0)
        {
            return $"{seconds / 60}m";
        }

        return $"{seconds}s";
    }
}
