using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Adjustment;

/// <summary>
/// The days of a market, in its local time. The history is kept by UTC day, while a corporate action takes effect on a
/// local day: at 00:30 UTC, New York still trades the evening of the day before.
/// </summary>
internal sealed class MarketDays
{
    private readonly TimeZoneInfo _timeZone;

    public MarketDays(TimeZoneInfo timeZone)
    {
        _timeZone = timeZone;
    }

    /// <summary>The local day of <paramref name="time"/>.</summary>
    public DateOnly DayOf(Timestamp time)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time.ToDateTime(), _timeZone));

    /// <summary>Local midnight at the start of <paramref name="day"/>.</summary>
    public Timestamp StartOf(DateOnly day)
    {
        var offset = _timeZone.GetUtcOffset(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified));
        return DayRange.StartOf(day) - new TimeSpanNs(offset.Ticks * TimeSpan.NanosecondsPerTick);
    }
}
