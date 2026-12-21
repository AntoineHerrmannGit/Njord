using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests.History;

public sealed class HistoryDayTests
{
    private static readonly DataProvenance _provenance = RetrievedAt(At(Monday, 23, 0));

    [Fact]
    public void Day_keeps_events_in_time_order()
    {
        var trades = Trades(Monday, 3);

        var day = new HistoryDay<Trade>(AppleTrades, Monday, _provenance, true, trades);

        Assert.Equal(trades, day.Events.ToArray());
    }

    [Fact]
    public void Events_out_of_time_order_are_rejected()
    {
        var trades = Trades(Monday, 3);
        (trades[0], trades[2]) = (trades[2], trades[0]);

        Assert.Throws<ArgumentException>(() => new HistoryDay<Trade>(AppleTrades, Monday, _provenance, true, trades));
    }

    [Fact]
    public void Event_of_another_day_is_rejected()
    {
        var tuesdayTrades = Trades(Monday.AddDays(1), 1);

        Assert.Throws<ArgumentException>(() => new HistoryDay<Trade>(AppleTrades, Monday, _provenance, true, tuesdayTrades));
    }

    [Fact]
    public void Event_of_another_instrument_is_rejected()
    {
        var otherSeries = new SeriesKey(new InstrumentId(7), MarketDataType.Trades, Polygon);

        Assert.Throws<ArgumentException>(() => new HistoryDay<Trade>(otherSeries, Monday, _provenance, true, Trades(Monday, 1)));
    }

    [Fact]
    public void Events_of_another_type_than_the_series_are_rejected()
    {
        var quotes = new SeriesKey(AppleTrades.Instrument, MarketDataType.Quotes, Polygon);

        Assert.Throws<ArgumentException>(() => new HistoryDay<Trade>(quotes, Monday, _provenance, true, Trades(Monday, 1)));
    }

    [Fact]
    public void Bars_of_another_period_than_the_series_are_rejected()
    {
        var hourBars = new SeriesKey(AppleTrades.Instrument, MarketDataType.Bars(BarPeriod.OneHour), Polygon);
        var price = Price.FromDecimal(1m);
        var minuteBar = new Bar(AppleTrades.Instrument, BarPeriod.OneMinute, At(Monday, 14, 30), price, price, price, price, Quantity.Zero);

        Assert.Throws<ArgumentException>(() => new HistoryDay<Bar>(hourBars, Monday, _provenance, true, new[] { minuteBar }));
    }

    [Fact]
    public void Data_of_another_source_is_rejected()
    {
        var csv = new DataProvenance(new DataSource("CSV"), "file", At(Monday, 23, 0), "1.0.0");

        Assert.Throws<ArgumentException>(() => new HistoryDay<Trade>(AppleTrades, Monday, csv, true, Trades(Monday, 1)));
    }

    [Theory]
    [InlineData(0, 10, 0, 10)]
    [InlineData(2, 5, 2, 3)]
    [InlineData(2, 2, 2, 0)]
    [InlineData(-5, 3, 0, 3)]
    [InlineData(8, 30, 8, 2)]
    [InlineData(20, 30, 10, 0)]
    public void Day_trimmed_to_a_period_keeps_the_events_within_it(int fromSecond, int untilSecond, int firstKept, int keptCount)
    {
        var trades = Trades(Monday, 10);
        var day = new HistoryDay<Trade>(AppleTrades, Monday, _provenance, true, trades);
        var open = At(Monday, 14, 30);

        var trimmed = day.Within(open + TimeSpanNs.FromSeconds(fromSecond), open + TimeSpanNs.FromSeconds(untilSecond));

        Assert.Equal(trades.Skip(firstKept).Take(keptCount), trimmed.Events.ToArray());
        Assert.Equal(day.Provenance, trimmed.Provenance);
    }
}
