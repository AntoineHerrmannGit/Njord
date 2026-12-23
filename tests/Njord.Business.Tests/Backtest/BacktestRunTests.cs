using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Backtest.Preparation;
using Njord.Backtest.Replay;
using Njord.Backtest.Results;
using Njord.Data.History;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Execution.Simulation;
using Njord.Host;
using Njord.Reference;
using Njord.Reference.CorporateActions;
using Njord.Reference.MarketRules;
using Njord.Storage;

namespace Njord.Business.Tests.Backtest;

/// <summary>
/// A strategy is judged on the history kept on the disk, with the rules of its market: what it would have earned, to the
/// cent, and the same again whenever it is run (BT-01, BT-07, BT-08).
/// </summary>
public sealed class BacktestRunTests : IDisposable
{
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly DateOnly _monday = new(2025, 11, 17);
    private static readonly DayRange _week = new(_monday, _monday.AddDays(4));
    private static readonly Timestamp _firstRun = DayRange.StartOf(_monday.AddDays(7));

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-backtest-").FullName;
    private readonly IHost _host;
    private readonly IMarketDataStore _store;
    private readonly BacktestPreparation _preparation;

    public BacktestRunTests()
    {
        _host = HostComposition.CreateBuilder([], [new("Njord:Data:Folder", _folder)]).Build();
        _store = _host.Services.GetRequiredService<IMarketDataStore>();
        var replays = new ReplayPreparation(_store, _host.Services.GetRequiredService<HistoricalDataService>());
        _preparation = new BacktestPreparation(replays, _host.Services.GetRequiredService<ICorporateActionStore>());
    }

    public void Dispose()
    {
        _host.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Strategy_earns_what_its_trades_bring_less_the_slippage_and_the_commissions()
    {
        // Given Apple, that rises until Wednesday, is split 2:1 on Wednesday evening, and falls on Thursday
        var apple = await DefineAppleAsync();
        await StoreAsync(apple.Id, _firstRun, 200m, 204m, 210m, 104m, 103m);
        await SplitAsync(apple.Id, _monday.AddDays(3));

        // When a strategy that follows the trend trades 100 shares, at 1 dollar an order
        var result = await RunAsync(apple);

        // Then it buys on Wednesday at 210.01, holds 200 shares after the split, sees on Thursday that 104 is less than half of
        // 210, and sells them on Friday at 102.99
        var trade = Assert.Single(result.RoundTrips);
        Assert.Equal((200m * 102.99m) - (100m * 210.01m) - 2m, trade.ProfitInBase);
        Assert.Equal([0m, 0m, -2m, -202m, -405m], result.Equity.Select(point => point.Equity - 50_000m));
        Assert.Equal((-405m, 2m), (result.Statistics.Profit, result.Statistics.Fees));
        Assert.Equal(["Submitted", "Accepted", "Filled", "Split", "Submitted", "Accepted", "Filled"], result.Journal.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task Backtest_run_again_after_a_correction_gives_the_same_result()
    {
        // Given a first run
        var apple = await DefineAppleAsync();
        await StoreAsync(apple.Id, _firstRun, 200m, 204m, 210m, 212m, 206m);
        var first = await RunAsync(apple);

        // When the vendor corrects its prices, a split is learnt later, and the same backtest runs again
        await StoreAsync(apple.Id, DayRange.StartOf(_monday.AddDays(30)), 300m, 290m, 280m, 270m, 260m);
        await SplitAsync(apple.Id, _monday.AddDays(3), DayRange.StartOf(_monday.AddDays(30)));
        var second = await RunAsync(apple);

        // Then nothing changed
        Assert.Equal(first.Journal, second.Journal);
        Assert.Equal(first.Equity, second.Equity);
    }

    [Fact]
    public async Task Results_are_kept_with_what_produced_them()
    {
        // Given a backtest that ran
        var apple = await DefineAppleAsync();
        await StoreAsync(apple.Id, _firstRun, 200m, 204m, 210m, 212m, 206m);
        var result = await RunAsync(apple);

        // When it is kept
        var services = new ServiceCollection();
        services.AddBacktestRunStore(_host.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>().GetSection("Njord:Data"));
        await using var container = services.BuildServiceProvider();
        var manifest = new BacktestManifest("trend-1", Definition(apple), "TrendFollower", new Dictionary<string, string> { ["quantity"] = "100" }, _firstRun, "1.0.0");
        await container.GetRequiredService<IBacktestRunStore>().SaveAsync(manifest, result, TestContext.Current.CancellationToken);

        // Then its folder holds the results and the settings
        var files = Directory.GetFiles(Path.Combine(_folder, "runs", "trend-1")).Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal(["equity.parquet", "journal.jsonl", "manifest.json", "positions.json", "statistics.json", "trades.json"], files);
    }

    private static SeriesKey Daily(InstrumentId instrument)
        => new(instrument, MarketDataType.Bars(BarPeriod.OneDay), _massive);

    private static BacktestDefinition Definition(Instrument apple)
        => new()
        {
            Instruments = [apple],
            PriceSeries = new Dictionary<InstrumentId, SeriesKey> { [apple.Id] = Daily(apple.Id) },
            WatchedSeries = [Daily(apple.Id)],
            Days = _week,
            AsOf = _firstRun,
            InitialCash = new Money(50_000m, new Currency("USD")),
            Commissions = new Dictionary<InstrumentId, CommissionSchedule> { [apple.Id] = new() { PerOrder = 1m } },
        };

    private async Task<BacktestResult> RunAsync(Instrument apple)
    {
        var preparation = await _preparation.PrepareAsync(Definition(apple), TestContext.Current.CancellationToken);
        Assert.Empty(preparation.Problems);
        Assert.Empty(preparation.Missing);
        return await preparation.Backtest!.RunAsync(new TrendFollower(apple.Id, 100m), TestContext.Current.CancellationToken);
    }

    private async Task<Instrument> DefineAppleAsync()
    {
        var symbol = NjordSymbol.Parse("EQ:AAPL.US");
        var reference = _host.Services.GetRequiredService<InstrumentReference>();
        await reference.RegisterAsync("Apple", symbol, new DateOnly(1980, 12, 12), [], TestContext.Current.CancellationToken);
        var definition = await _host.Services.GetRequiredService<InstrumentDefinitionReader>().ReadAsync(symbol, _monday, TestContext.Current.CancellationToken);
        return definition.Instrument!;
    }

    private Task SplitAsync(InstrumentId apple, DateOnly exDate, Timestamp? recordedAt = null)
    {
        var split = new Split(apple, exDate, recordedAt ?? DayRange.StartOf(_monday), new ShareRatio(2, 1));
        var book = new CorporateActionBook(apple, [new CorporateActionEntry(split, _massive, WithdrawnAt: null)], []);
        return _host.Services.GetRequiredService<ICorporateActionStore>().SaveAsync(book, TestContext.Current.CancellationToken);
    }

    /// <summary>Stores a flat daily bar for each day of the week.</summary>
    private async Task StoreAsync(InstrumentId apple, Timestamp retrievedAt, params decimal[] prices)
    {
        var provenance = new DataProvenance(_massive, "stocks/bars", retrievedAt, "1.0.0");
        foreach (var (day, price) in _week.Days.Zip(prices))
        {
            var level = Price.FromDecimal(price);
            Bar[] bars = [new Bar(apple, BarPeriod.OneDay, DayRange.StartOf(day), level, level, level, level, Quantity.FromDecimal(1_000m))];
            await _store.WriteDayAsync(new HistoryDay<Bar>(Daily(apple), day, provenance, isComplete: true, bars), TestContext.Current.CancellationToken);
        }
    }
}
