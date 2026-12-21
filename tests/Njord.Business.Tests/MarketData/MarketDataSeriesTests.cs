using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// Market data is kept series by series, one per instrument, type and source, and retrieved day by day: the origin of
/// every value stays known, and a request is answered from whole days of history.
/// </summary>
public sealed class MarketDataSeriesTests
{
    private static readonly InstrumentId _apple = new(1842);
    private static readonly DataSource _polygon = new("POLYGON");
    private static readonly DataSource _csvImport = new("CSV");

    [Fact]
    public void Trades_of_one_instrument_from_two_sources_are_kept_apart_with_their_origin()
    {
        // Given Apple trades retrieved from Polygon and imported from a CSV file
        var retrievedAt = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 18, 0, 0, DateTimeKind.Utc));
        var fromPolygon = new SeriesKey(_apple, MarketDataType.Trades, _polygon);
        var fromCsv = new SeriesKey(_apple, MarketDataType.Trades, _csvImport);
        var polygonDay = new DataProvenance(_polygon, "stocks/trades", retrievedAt, "1.0.0");

        // When the two series are named
        var names = new[] { fromPolygon.ToString(), fromCsv.ToString() };

        // Then they are two series, and a day from Polygon says where and when it was obtained
        Assert.Equal(["#1842/trades/POLYGON", "#1842/trades/CSV"], names);
        Assert.Equal(fromPolygon.Source, polygonDay.Source);
        Assert.Equal("stocks/trades", polygonDay.Dataset);
    }

    [Fact]
    public void Evening_session_across_midnight_is_answered_from_two_days_of_history()
    {
        // Given a request for the trades from 21 December 22:00 to 22 December 01:00 UTC
        var from = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 22, 0, 0, DateTimeKind.Utc));
        var until = Timestamp.FromDateTime(new DateTime(2026, 12, 22, 1, 0, 0, DateTimeKind.Utc));

        // When the days of history it needs are listed
        var days = DayRange.Covering(from, until);

        // Then both UTC days are needed, and only them
        Assert.Equal([new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 22)], days.Days);
    }

    [Fact]
    public void Minute_bar_of_the_open_is_only_known_once_the_minute_is_over()
    {
        // Given the 14:30 UTC minute bar of Apple
        var open = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 14, 30, 0, DateTimeKind.Utc));
        var bar = new Bar(
            _apple,
            BarPeriod.OneMinute,
            open,
            Price.FromDecimal(250.10m),
            Price.FromDecimal(250.80m),
            Price.FromDecimal(249.95m),
            Price.FromDecimal(250.60m),
            Quantity.FromDecimal(1_250_000m));

        // When a replay asks when it may deliver the bar
        var knownAt = bar.End;

        // Then it is at 14:31, never earlier, so a backtest cannot see the close of the minute before it happened
        Assert.Equal(Timestamp.FromDateTime(new DateTime(2026, 12, 21, 14, 31, 0, DateTimeKind.Utc)), knownAt);
    }

    [Fact]
    public void Quote_with_nobody_offering_keeps_an_undefined_ask()
    {
        // Given a quote of a halted stock with bids and no offer
        var time = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc));
        var quote = new Quote(
            _apple,
            time,
            time + TimeSpanNs.FromMicroseconds(350),
            Price.FromDecimal(250.00m),
            Quantity.FromDecimal(300m),
            Price.Undefined,
            Quantity.Zero);

        // When a strategy reads its sides
        var hasAsk = quote.Ask.IsDefined;

        // Then the bid is there and the ask is marked as missing, not as a zero price
        Assert.True(quote.Bid.IsDefined);
        Assert.False(hasAsk);
        Assert.Equal(TimeSpanNs.FromMicroseconds(350), quote.ReceiveTime - quote.ExchangeTime);
    }
}
