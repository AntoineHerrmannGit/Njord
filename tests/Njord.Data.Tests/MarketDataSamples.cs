using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Data.Tests;

/// <summary>Series, days and events shared by the tests.</summary>
internal static class MarketDataSamples
{
    public static readonly DataSource Polygon = new("POLYGON");

    public static readonly SeriesKey AppleTrades = new(new InstrumentId(1842), MarketDataType.Trades, Polygon);

    public static readonly DateOnly Monday = new(2026, 12, 14);

    /// <summary>
    /// <paramref name="count"/> trades of the series on <paramref name="day"/>, one per second from 14:30 UTC, priced
    /// from <paramref name="firstPrice"/> up by one cent each.
    /// </summary>
    public static Trade[] Trades(DateOnly day, int count, decimal firstPrice = 100m)
    {
        var open = At(day, 14, 30);
        var trades = new Trade[count];
        for (var index = 0; index < count; index++)
        {
            var time = open + TimeSpanNs.FromSeconds(index);
            var price = Price.FromDecimal(firstPrice + (index * 0.01m));
            trades[index] = new Trade(AppleTrades.Instrument, time, time + TimeSpanNs.FromMicroseconds(200), price, Quantity.FromDecimal(100m));
        }

        return trades;
    }

    /// <summary>The instant <paramref name="hour"/>:<paramref name="minute"/> UTC on <paramref name="day"/>.</summary>
    public static Timestamp At(DateOnly day, int hour, int minute)
        => DayRange.StartOf(day) + TimeSpanNs.FromSeconds((hour * 3_600) + (minute * 60));

    /// <summary>A provenance of the sample source, retrieved at <paramref name="retrievedAt"/>.</summary>
    public static DataProvenance RetrievedAt(Timestamp retrievedAt)
        => new(Polygon, "stocks/trades", retrievedAt, "1.0.0");
}
