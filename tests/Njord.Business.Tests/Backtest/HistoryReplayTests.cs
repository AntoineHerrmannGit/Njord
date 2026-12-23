using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Backtest.Replay;
using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;
using Njord.Host;
using Njord.Reference;
using Njord.Reference.MarketRules;

namespace Njord.Business.Tests.Backtest;

/// <summary>
/// A backtest lives through the history as it happened: each price arrives when it became known, on the hours of the
/// market, and running it again gives the same story, even after the vendor corrected its data (BT-08).
/// </summary>
public sealed class HistoryReplayTests : IDisposable
{
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly DateOnly _thanksgiving = new(2025, 11, 27);
    private static readonly DateOnly _friday = new(2025, 11, 28);
    private static readonly Timestamp _firstRun = At(_friday.AddDays(3), 9, 0);

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-replay-").FullName;
    private readonly IHost _host;
    private readonly IMarketDataStore _store;
    private readonly ReplayPreparation _preparation;

    public HistoryReplayTests()
    {
        _host = HostComposition.CreateBuilder([], [new("Njord:Data:Folder", _folder)]).Build();
        _store = _host.Services.GetRequiredService<IMarketDataStore>();
        _preparation = new ReplayPreparation(_store, _host.Services.GetRequiredService<HistoricalDataService>());
    }

    public void Dispose()
    {
        _host.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Strategy_sees_each_price_when_it_became_known_on_the_hours_of_the_market()
    {
        // Given the hourly and daily bars of Apple over Thanksgiving, closed, and the next day, shortened
        var apple = await DefineAppleAsync();
        await StoreAsync(apple, 250m, _firstRun);

        // When these two days are replayed
        var watcher = await ReplayAsync(apple);

        // Then nothing happens on Thanksgiving, the market closes at 13:00 in New York, and no bar comes before its end
        Assert.Equal(["28 14:30 opening", "28 17:00 1h 250 open", "28 18:00 1h 251 open", "28 18:00 closing", "29 00:00 1d 251 closed"], watcher.Journal);
        Assert.Equal(0, watcher.BarsBeforeTheirEnd);
    }

    [Fact]
    public async Task Replay_run_again_after_a_correction_tells_the_same_story()
    {
        // Given a replay that ran once
        var apple = await DefineAppleAsync();
        await StoreAsync(apple, 250m, _firstRun);
        var first = await ReplayAsync(apple);

        // When the vendor corrects its prices, and the same replay runs again
        await StoreAsync(apple, 300m, At(_friday.AddDays(10), 9, 0));
        var second = await ReplayAsync(apple);

        // Then it sees the prices of the first run
        Assert.Equal(first.Journal, second.Journal);
    }

    [Fact]
    public async Task Missing_history_is_told_before_the_replay_starts()
    {
        // Given only the hourly bars of Apple
        var apple = await DefineAppleAsync();
        await StoreBarsAsync(apple.Id, BarPeriod.OneHour, 250m, _firstRun);

        // When a replay also needs its daily bars
        var result = await _preparation.PrepareAsync(Plan(apple), TestContext.Current.CancellationToken);

        // Then it does not start, and names the series and the days to load
        Assert.Null(result.Replay);
        Assert.Equal(new MissingHistory(Series(apple.Id, BarPeriod.OneDay), new DayRange(_thanksgiving, _friday), MissingHistoryReason.NotLoaded), Assert.Single(result.Missing));
    }

    private static Timestamp At(DateOnly day, int hour, int minute)
        => DayRange.StartOf(day) + TimeSpanNs.FromSeconds((hour * 3_600) + (minute * 60));

    private static SeriesKey Series(InstrumentId instrument, BarPeriod period)
        => new(instrument, MarketDataType.Bars(period), _massive);

    private static ReplayPlan Plan(Instrument apple)
    {
        var universe = TradableUniverse.Build([apple], _thanksgiving, _friday);
        SeriesKey[] series = [Series(apple.Id, BarPeriod.OneHour), Series(apple.Id, BarPeriod.OneDay)];
        return new ReplayPlan(series, universe.Sessions, DayRange.StartOf(_thanksgiving), DayRange.StartOf(_friday.AddDays(1)), _firstRun);
    }

    private static Bar BarAt(InstrumentId instrument, BarPeriod period, Timestamp start, decimal price)
    {
        var level = Price.FromDecimal(price);
        return new Bar(instrument, period, start, level, level, level, level, Quantity.FromDecimal(100m));
    }

    private async Task<PriceWatcher> ReplayAsync(Instrument apple)
    {
        var result = await _preparation.PrepareAsync(Plan(apple), TestContext.Current.CancellationToken);
        Assert.NotNull(result.Replay);
        var watcher = new PriceWatcher(result.Replay.Clock);
        await result.Replay.RunAsync(watcher, TestContext.Current.CancellationToken);
        return watcher;
    }

    private async Task<Instrument> DefineAppleAsync()
    {
        var symbol = NjordSymbol.Parse("EQ:AAPL.US");
        var reference = _host.Services.GetRequiredService<InstrumentReference>();
        await reference.RegisterAsync("Apple", symbol, new DateOnly(1980, 12, 12), [], TestContext.Current.CancellationToken);
        var definition = await _host.Services.GetRequiredService<InstrumentDefinitionReader>().ReadAsync(symbol, _friday, TestContext.Current.CancellationToken);
        return definition.Instrument!;
    }

    private async Task StoreAsync(Instrument apple, decimal price, Timestamp retrievedAt)
    {
        await StoreBarsAsync(apple.Id, BarPeriod.OneHour, price, retrievedAt);
        await StoreBarsAsync(apple.Id, BarPeriod.OneDay, price, retrievedAt);
    }

    /// <summary>Stores an empty Thanksgiving, and on Friday two hourly bars, or the daily one that ends on the same price.</summary>
    private async Task StoreBarsAsync(InstrumentId instrument, BarPeriod period, decimal price, Timestamp retrievedAt)
    {
        Bar[] bars = period == BarPeriod.OneDay
            ? [BarAt(instrument, period, At(_friday, 0, 0), price + 1)]
            : [BarAt(instrument, period, At(_friday, 16, 0), price), BarAt(instrument, period, At(_friday, 17, 0), price + 1)];
        var provenance = new DataProvenance(_massive, "stocks/bars", retrievedAt, "1.0.0");
        var series = Series(instrument, period);
        await _store.WriteDayAsync(new HistoryDay<Bar>(series, _thanksgiving, provenance, isComplete: true, ReadOnlyMemory<Bar>.Empty), TestContext.Current.CancellationToken);
        await _store.WriteDayAsync(new HistoryDay<Bar>(series, _friday, provenance, isComplete: true, bars), TestContext.Current.CancellationToken);
    }
}
