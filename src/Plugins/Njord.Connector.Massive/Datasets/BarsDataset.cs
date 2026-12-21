using System.Globalization;
using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>
/// Time bars, <c>GET /v2/aggs/ticker/{ticker}/range/{multiplier}/{timespan}/{from}/{to}</c>, as traded (not adjusted
/// for splits or dividends: adjustments are Njord's own, from corporate actions). Bars of a second, a minute or an hour;
/// Massive cuts daily bars on the New York day, not the UTC day of Njord, so they are not offered.
/// </summary>
internal sealed class BarsDataset : IMassiveDataset<Bar>
{
    private const long NanosecondsPerSecond = 1_000_000_000;
    private const long NanosecondsPerMillisecond = 1_000_000;
    private const long SecondsPerMinute = 60;
    private const long SecondsPerHour = 3_600;

    public string Name
        => "v2/aggs";

    public string? FindUncovered(SeriesKey series)
    {
        var period = PeriodOf(series);
        if (period == BarPeriod.OneDay)
        {
            return "Massive cuts daily bars on the New York day, not the UTC day: build them from hourly or minute bars.";
        }

        return null;
    }

    public string FirstPage(string code, SeriesKey series, Timestamp from, Timestamp until)
    {
        var seconds = PeriodOf(series).Length.Nanoseconds / NanosecondsPerSecond;
        long multiplier;
        string timespan;
        if (seconds % SecondsPerHour == 0)
        {
            multiplier = seconds / SecondsPerHour;
            timespan = "hour";
        }
        else if (seconds % SecondsPerMinute == 0)
        {
            multiplier = seconds / SecondsPerMinute;
            timespan = "minute";
        }
        else
        {
            multiplier = seconds;
            timespan = "second";
        }

        var firstMillisecond = from.Nanoseconds / NanosecondsPerMillisecond;
        var lastMillisecond = (until.Nanoseconds / NanosecondsPerMillisecond) - 1;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"v2/aggs/ticker/{Uri.EscapeDataString(code)}/range/{multiplier}/{timespan}/{firstMillisecond}/{lastMillisecond}?adjusted=false&sort=asc&limit={TickPages.PageSize}");
    }

    public MassivePage<Bar> ReadPage(JsonElement page, SeriesKey series)
    {
        var period = PeriodOf(series);
        var bars = new List<Bar>();
        foreach (var result in MassiveJson.Results(page))
        {
            bars.Add(new Bar(
                series.Instrument,
                period,
                MassiveJson.ReadMilliseconds(result, "t"),
                MassiveJson.ReadPrice(result, "o"),
                MassiveJson.ReadPrice(result, "h"),
                MassiveJson.ReadPrice(result, "l"),
                MassiveJson.ReadPrice(result, "c"),
                MassiveJson.ReadQuantity(result, "v")));
        }

        return new MassivePage<Bar>(bars, MassiveJson.NextPage(page));
    }

    private static BarPeriod PeriodOf(SeriesKey series)
    {
        if (series.Type.BarPeriod is null)
        {
            throw new ArgumentException($"{series} is not a series of bars.", nameof(series));
        }

        return series.Type.BarPeriod.Value;
    }
}
