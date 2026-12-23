using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Backtest.Requests;
using Njord.Backtest.Results;
using Njord.Data;
using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine;
using Njord.Reference;
using Njord.Reference.CorporateActions;

namespace Njord.Backtest.Tests.Requests;

public sealed class BacktestRunnerTests : IAsyncDisposable
{
    private static readonly DateOnly _monday = new(2026, 12, 14);
    private static readonly DataSource _source = new("TEST");
    private static readonly Timestamp _now = DayRange.StartOf(_monday.AddDays(30));

    private readonly InMemoryMarketDataStore _store = new();
    private readonly MemoryRunStore _runs = new();
    private readonly ServiceProvider _services;

    public BacktestRunnerTests()
    {
        const string rule = "Njord:Reference:MarketRules:shares:";
        const string options = "Njord:Reference:MarketRules:options:";
        const string calendar = "Njord:Reference:Calendars:NY:";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [rule + "Symbols:0"] = "EQ:*.US",
            [rule + "Venue"] = "XNYS",
            [rule + "Currency"] = "USD",
            [rule + "Ticks:0"] = "0.01",
            [rule + "Lot"] = "1",
            [rule + "Multiplier"] = "1",
            [rule + "Calendar"] = "NY",
            [options + "Symbols:0"] = "OPT:*.US.*",
            [options + "Venue"] = "XCBO",
            [options + "Currency"] = "USD",
            [options + "Ticks:0"] = "0.01",
            [options + "Lot"] = "1",
            [options + "Multiplier"] = "100",
            [options + "Calendar"] = "NY",
            [options + "Settlement"] = "Physical",
            [options + "Exercise"] = "American",
            [calendar + "TimeZone"] = "America/New_York",
            [calendar + "Sessions:0"] = "09:30-16:00",
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IClock>(new ReplayClock(_now));
        services.AddSingleton<IMarketDataStore>(_store);
        services.AddSingleton<IReferenceDataStore>(new InMemoryReferenceDataStore());
        services.AddSingleton<ICorporateActionStore>(new InMemoryCorporateActionStore());
        services.AddSingleton<IBacktestRunStore>(_runs);
        services
            .AddInstrumentReference()
            .AddMarketRules(configuration.GetSection("Njord:Reference"))
            .AddMarketDataHistory(configuration.GetSection("Njord:Data"))
            .AddTradingAgents()
            .AddBacktest();
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }

    public ValueTask DisposeAsync()
        => _services.DisposeAsync();

    [Fact]
    public async Task Request_by_symbol_is_run_and_kept()
    {
        var apple = await RegisterAsync("EQ:AAPL.US", new DateOnly(1980, 12, 12));
        await StoreAsync(apple, new DayRange(_monday, _monday.AddDays(4)), 100m, 100m, 110m, 110m, 120m);

        var report = await RunAsync(Request("""{ "symbol": "EQ:AAPL.US", "prices": "bars-1d", "commission": { "perOrder": 1 } }"""));

        // 95 % of 10 000 buys 95 shares at 100, plus the slippage of one tick.
        Assert.Empty(report.Problems);
        var (manifest, result) = _runs.Runs["run-1"];
        Assert.Equal((95m * 20m) - 0.95m - 1m, result.Statistics.Profit);
        Assert.Equal(("Reference", "buy-and-hold", _now), (manifest.Name, manifest.Agent, manifest.AsOf));
        Assert.Contains("already kept", Assert.Single((await RunAsync("{}")).Problems), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Contract_listed_and_ended_during_the_backtest_is_found_by_its_symbol()
    {
        var apple = await RegisterAsync("EQ:AAPL.US", new DateOnly(1980, 12, 12));
        var option = await RegisterAsync("OPT:AAPL.US.2026-12-16.C.95", _monday.AddDays(1));
        await StoreAsync(apple, new DayRange(_monday, _monday.AddDays(4)), 100m, 100m, 100m, 100m, 100m);
        await StoreAsync(option, new DayRange(_monday.AddDays(1), _monday.AddDays(2)), 5m, 5m);

        var report = await RunAsync(Request("""
            { "symbol": "EQ:AAPL.US", "prices": "bars-1d", "commission": {} },
            { "symbol": "OPT:AAPL.US.2026-12-16.C.95", "prices": "bars-1d", "watched": [], "commission": {} }
            """));

        Assert.Empty(report.Problems);
        Assert.Empty(report.Missing);
        Assert.NotNull(report.Result);
    }

    [Fact]
    public async Task Missing_history_is_told_by_symbol()
    {
        await RegisterAsync("EQ:AAPL.US", _monday.AddDays(2));

        var report = await RunAsync(Request("""{ "symbol": "EQ:AAPL.US", "prices": "bars-1d", "commission": {} }"""));

        // The share is listed on Wednesday: nothing is missing before.
        var missing = Assert.Single(report.Missing);
        Assert.Equal(("EQ:AAPL.US", new DayRange(_monday.AddDays(2), _monday.AddDays(4))), (missing.Symbol.Text, missing.History.Days));
        Assert.Empty(_runs.Runs);
    }

    [Theory]
    [InlineData("\"agent\"", "\"agnt\"", "agnt")]
    [InlineData("\"buy-and-hold\"", "\"sell\"", "there are: buy-and-hold")]
    [InlineData("\"parameters\": {}", "\"parameters\": { \"invested\": \"2\" }", "up to 1")]
    [InlineData("2026-12-18", "2026-12-01", "before the first")]
    [InlineData("2026-12-18", "2027-12-18", "is not over")]
    [InlineData("\"USD\"", "\"dollars\"", "is not a currency")]
    [InlineData("10000", "0", "must be positive")]
    [InlineData("\"TEST\"", "\"a b\"", "is not a source name")]
    [InlineData("\"source\": \"TEST\",", "", "has no source")]
    [InlineData("bars-1d", "candles", "is not a type of market data")]
    [InlineData("EQ:AAPL.US", "AAPL", "is not a Njord symbol")]
    [InlineData("EQ:AAPL.US", "EQ:MSFT.US", "import it first")]
    [InlineData("\"commission\": {}", "\"commission\": null", "no commission schedule")]
    [InlineData("\"commission\": {}", "\"commission\": { \"perOrder\": -1 }", "")]
    public async Task Wrong_request_is_refused_with_its_reason(string right, string wrong, string reason)
    {
        await RegisterAsync("EQ:AAPL.US", new DateOnly(1980, 12, 12));
        var request = Request("""{ "symbol": "EQ:AAPL.US", "prices": "bars-1d", "commission": {} }""");
        Assert.Contains(right, request, StringComparison.Ordinal);
        await StoreAsync(new InstrumentId(1), new DayRange(_monday, _monday.AddDays(4)));

        var report = await RunAsync(request.Replace(right, wrong, StringComparison.Ordinal));

        Assert.Null(report.Result);
        Assert.Contains(reason, Assert.Single(report.Problems), StringComparison.Ordinal);
    }

    private static string Request(string instruments)
        => $$"""
            {
              // A comment is allowed.
              "name": "Reference",
              "agent": "buy-and-hold",
              "parameters": {},
              "firstDay": "2026-12-14",
              "lastDay": "2026-12-18",
              "initialCash": 10000,
              "currency": "USD",
              "source": "TEST",
              "instruments": [ {{instruments}} ],
            }
            """;

    private Task<BacktestReport> RunAsync(string request)
        => _services.GetRequiredService<BacktestRunner>().RunAsync("run-1", request, progress: null, TestContext.Current.CancellationToken);

    private async Task<InstrumentId> RegisterAsync(string symbol, DateOnly since)
    {
        var reference = _services.GetRequiredService<InstrumentReference>();
        await reference.RegisterAsync(symbol, NjordSymbol.Parse(symbol), since, [], TestContext.Current.CancellationToken);
        return (await reference.ResolveAsync(NjordSymbol.Parse(symbol), since, TestContext.Current.CancellationToken))!.Value;
    }

    /// <summary>Stores a flat daily bar for each of <paramref name="days"/> that has a price, and no data for the others.</summary>
    private async Task StoreAsync(InstrumentId instrument, DayRange days, params decimal[] prices)
    {
        var series = new SeriesKey(instrument, MarketDataType.Bars(BarPeriod.OneDay), _source);
        var remaining = new Queue<decimal>(prices);
        foreach (var day in days.Days)
        {
            var bars = Array.Empty<Bar>();
            if (remaining.TryDequeue(out var value))
            {
                var level = Price.FromDecimal(value);
                bars = [new Bar(instrument, BarPeriod.OneDay, DayRange.StartOf(day), level, level, level, level, Quantity.FromDecimal(1_000m))];
            }

            var provenance = new DataProvenance(_source, "test", DayRange.StartOf(day.AddDays(1)), "1.0.0");
            await _store.WriteDayAsync(new HistoryDay<Bar>(series, day, provenance, isComplete: true, bars), TestContext.Current.CancellationToken);
        }
    }
}
