using System.Globalization;
using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>
/// Time bars of futures, <c>GET /futures/v1/aggs/{ticker}</c>, with a volume in contracts. Bars of a second, a minute or
/// an hour; Massive cuts daily bars on the session of the exchange, not the UTC day of Njord, so they are not offered.
/// </summary>
internal sealed class FutureBarsDataset : IMassiveDataset<Bar>
{
    public string Name
        => "futures/v1/aggs";

    public string? FindUncovered(SeriesKey series)
    {
        if (BarStep.PeriodOf(series) == BarPeriod.OneDay)
        {
            return "Massive cuts the daily bars of futures on the exchange session, not the UTC day: build them from hourly or minute bars.";
        }

        return null;
    }

    public string FirstPage(string code, SeriesKey series, Timestamp from, Timestamp until)
    {
        var step = BarStep.Of(BarStep.PeriodOf(series));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"futures/v1/aggs/{Uri.EscapeDataString(code)}?resolution={step.Count}{NameOf(step.Unit)}&window_start.gte={from.Nanoseconds}&window_start.lt={until.Nanoseconds}&sort=window_start.asc&limit={TickPages.PageSize}");
    }

    public MassivePage<Bar> ReadPage(JsonElement page, SeriesKey series)
    {
        var period = BarStep.PeriodOf(series);
        var bars = new List<Bar>();
        foreach (var result in MassiveJson.Results(page))
        {
            bars.Add(new Bar(
                series.Instrument,
                period,
                MassiveJson.ReadNanoseconds(result, "window_start"),
                MassiveJson.ReadPrice(result, "open"),
                MassiveJson.ReadPrice(result, "high"),
                MassiveJson.ReadPrice(result, "low"),
                MassiveJson.ReadPrice(result, "close"),
                MassiveJson.ReadQuantity(result, "volume")));
        }

        return new MassivePage<Bar>(bars, MassiveJson.NextPage(page));
    }

    private static string NameOf(BarUnit unit)
    {
        switch (unit)
        {
            case BarUnit.Second:
                return "sec";
            case BarUnit.Minute:
                return "min";
            case BarUnit.Hour:
                return "hour";
            default:
                throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown unit.");
        }
    }
}
