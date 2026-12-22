using Njord.Domain.MarketData;

namespace Njord.Connector.Massive.Datasets;

/// <summary>The length of a bar in the largest whole unit, as Massive asks for it: 5 minutes, not 300 seconds.</summary>
/// <param name="Count">How many units.</param>
/// <param name="Unit">The unit.</param>
internal sealed record BarStep(long Count, BarUnit Unit)
{
    private const long NanosecondsPerSecond = 1_000_000_000;
    private const long SecondsPerMinute = 60;
    private const long SecondsPerHour = 3_600;

    public static BarStep Of(BarPeriod period)
    {
        var seconds = period.Length.Nanoseconds / NanosecondsPerSecond;
        if (seconds % SecondsPerHour == 0)
        {
            return new BarStep(seconds / SecondsPerHour, BarUnit.Hour);
        }

        if (seconds % SecondsPerMinute == 0)
        {
            return new BarStep(seconds / SecondsPerMinute, BarUnit.Minute);
        }

        return new BarStep(seconds, BarUnit.Second);
    }

    /// <summary>The length of the bars of <paramref name="series"/>.</summary>
    public static BarPeriod PeriodOf(SeriesKey series)
    {
        if (series.Type.BarPeriod is null)
        {
            throw new ArgumentException($"{series} is not a series of bars.", nameof(series));
        }

        return series.Type.BarPeriod.Value;
    }
}
