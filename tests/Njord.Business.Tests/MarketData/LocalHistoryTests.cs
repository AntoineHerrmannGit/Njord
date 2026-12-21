using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// The local history keeps what was downloaded from a paying vendor, so a complete day is never paid twice; today is
/// downloaded again until the vendor has settled it; a correction of the vendor is a new version, and a backtest can
/// read the history exactly as it was known when it first ran.
/// </summary>
public sealed class LocalHistoryTests
{
    private static readonly DataSource _polygon = new("POLYGON");
    private static readonly SeriesKey _appleTrades = new(new InstrumentId(1842), MarketDataType.Trades, _polygon);
    private static readonly DateOnly _monday = new(2026, 12, 14);
    private static readonly DateOnly _friday = new(2026, 12, 18);

    private readonly ReplayClock _clock = new(At(_friday, 18, 0));
    private readonly PayingProvider _vendor;
    private readonly HistoricalDataService _history;

    public LocalHistoryTests()
    {
        _vendor = new PayingProvider(_clock, _polygon);
        _history = new HistoricalDataService(new InMemoryMarketDataStore(), new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([_vendor]), new NoMarketDataCache(), _clock);
    }

    [Fact]
    public async Task Week_of_trades_downloaded_once_is_never_paid_again()
    {
        // Given a researcher who loaded the trades of Apple from Monday to Friday, on Friday evening
        _vendor.Publish(_monday, AppleTrades(_monday, 250m));
        await ReadTradesAsync(_monday, _friday);
        var billedAfterFirstLoad = _vendor.BilledDays;

        // When three backtests read the same week again later in the evening
        for (var run = 0; run < 3; run++)
        {
            Later(TimeSpanNs.FromSeconds(600));
            await ReadTradesAsync(_monday, _friday);
        }

        // Then the four complete days were paid once; only Friday, still open, was downloaded again
        Assert.Equal(5, billedAfterFirstLoad);
        Assert.Equal(5 + 3, _vendor.BilledDays);
    }

    [Fact]
    public async Task Today_is_downloaded_again_until_the_vendor_has_settled_it()
    {
        // Given Friday's trades read during the session
        _vendor.Publish(_friday, AppleTrades(_friday, 250m)[..2]);
        var duringSession = await ReadTradesAsync(_friday, _friday);

        // When the session ends, and Friday is read again once the vendor has settled it
        _vendor.Publish(_friday, AppleTrades(_friday, 250m));
        _clock.TryAdvanceTo(At(_friday.AddDays(1), 3, 0));
        var afterSettlement = await ReadTradesAsync(_friday, _friday);
        Later(TimeSpanNs.FromSeconds(600));
        await ReadTradesAsync(_friday, _friday);

        // Then the first reading had the trades so far, the second the whole day, and the third paid nothing
        Assert.Equal(2, duringSession.Count);
        Assert.Equal(4, afterSettlement.Count);
        Assert.Equal(1 + 1, _vendor.BilledDays);
    }

    [Fact]
    public async Task Backtest_run_again_after_a_correction_sees_the_prices_it_first_saw()
    {
        // Given a backtest that ran on Monday's trades on Friday evening
        _vendor.Publish(_monday, AppleTrades(_monday, 250m));
        var firstRun = await ReadTradesAsync(_monday, _monday);
        var firstRunTime = _clock.Now;

        // When the vendor corrects Monday's prices, and the correction is asked for the next week
        _clock.TryAdvanceTo(At(_friday.AddDays(3), 9, 0));
        _vendor.Publish(_monday, AppleTrades(_monday, 251m));
        var refresh = await _history.RefreshAsync<Trade>(_appleTrades, new DayRange(_monday, _monday), TestContext.Current.CancellationToken);

        // Then today's readings get the corrected prices, and the backtest run as of its first run gets the old ones
        var current = await ReadTradesAsync(_monday, _monday);
        var asFirstRun = await _history.GetAsOfAsync<Trade>(
            _appleTrades, DayRange.StartOf(_monday), DayRange.StartOf(_monday.AddDays(1)), firstRunTime, TestContext.Current.CancellationToken);
        Assert.Equal(1, refresh.CorrectedDays);
        Assert.Equal(Price.FromDecimal(251m), current[0].Price);
        Assert.Equal(firstRun, await AllTradesAsync(asFirstRun));
    }

    [Fact]
    public async Task Vendor_outage_says_which_days_are_missing_and_keeps_the_others()
    {
        // Given Monday and Tuesday already in the history
        await ReadTradesAsync(_monday, _monday.AddDays(1));

        // When the vendor is down and the whole week is asked for
        _vendor.IsDown = true;
        Later(TimeSpanNs.FromSeconds(60));
        var result = await _history.GetAsync<Trade>(
            _appleTrades, DayRange.StartOf(_monday), DayRange.StartOf(_friday), TestContext.Current.CancellationToken);

        // Then the reading fails, naming the days it lacks, and Monday and Tuesday can still be read without the vendor
        Assert.Equal(HistoryFailureReason.ProviderFailed, result.Failure!.Reason);
        Assert.Equal(new DayRange(_monday.AddDays(2), _monday.AddDays(3)), result.Failure.Days);
        Assert.Empty(await ReadTradesAsync(_monday, _monday.AddDays(1)));
        Assert.Equal(2, _vendor.BilledDays);
    }

    private static Trade[] AppleTrades(DateOnly day, decimal price)
    {
        var open = At(day, 14, 30);
        var trades = new Trade[4];
        for (var index = 0; index < trades.Length; index++)
        {
            var time = open + TimeSpanNs.FromSeconds(index);
            trades[index] = new Trade(_appleTrades.Instrument, time, time, Price.FromDecimal(price), Quantity.FromDecimal(100m));
        }

        return trades;
    }

    private static Timestamp At(DateOnly day, int hour, int minute)
        => DayRange.StartOf(day) + TimeSpanNs.FromSeconds((hour * 3_600) + (minute * 60));

    private static async Task<List<Trade>> AllTradesAsync(HistoryResult<Trade> result)
    {
        Assert.True(result.IsSuccess);
        var trades = new List<Trade>();
        await foreach (var day in result.Days.WithCancellation(TestContext.Current.CancellationToken))
        {
            trades.AddRange(day.Events.ToArray());
        }

        return trades;
    }

    private async Task<List<Trade>> ReadTradesAsync(DateOnly first, DateOnly last)
    {
        var result = await _history.GetAsync<Trade>(
            _appleTrades, DayRange.StartOf(first), DayRange.StartOf(last.AddDays(1)), TestContext.Current.CancellationToken);
        return await AllTradesAsync(result);
    }

    private void Later(TimeSpanNs duration)
        => _clock.TryAdvanceTo(_clock.Now + duration);
}
