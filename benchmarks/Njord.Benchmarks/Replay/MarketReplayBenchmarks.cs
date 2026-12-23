using BenchmarkDotNet.Attributes;
using Njord.Backtest.Replay;
using Njord.Benchmarks.Storage;
using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Benchmarks.Replay;

/// <summary>
/// Cost of one event of a replay, from a history in memory: the merge alone, without files nor strategy (NF-03). One
/// day of trades and quotes of a liquid stock, and a month of minute bars of a hundred stocks.
/// </summary>
[MemoryDiagnoser]
public class MarketReplayBenchmarks
{
    private const int TickCount = 4_000_000;
    private const int StockCount = 100;
    private const int DayCount = 20;
    private const int BarsPerDay = 390;

    private static readonly DataSource _source = new("TEST");

    private ReplayPreparation _preparation = null!;
    private ReplayPlan _ticks = null!;
    private ReplayPlan _bars = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        var store = new InMemoryMarketDataStore();
        var day = MarketDayGenerator.Day;
        var trades = new SeriesKey(MarketDayGenerator.Instrument, MarketDataType.Trades, _source);
        var quotes = new SeriesKey(MarketDayGenerator.Instrument, MarketDataType.Quotes, _source);
        await StoreAsync(store, trades, day, MarketDayGenerator.Trades(TickCount / 4));
        await StoreAsync(store, quotes, day, MarketDayGenerator.Quotes(TickCount * 3 / 4));
        _ticks = Plan([trades, quotes], day, 1);

        var stocks = new List<SeriesKey>();
        for (var stock = 1; stock <= StockCount; stock++)
        {
            var series = new SeriesKey(new InstrumentId(stock), MarketDataType.Bars(BarPeriod.OneMinute), _source);
            stocks.Add(series);
            for (var index = 0; index < DayCount; index++)
            {
                await StoreAsync(store, series, day.AddDays(index), MinutesOf(series.Instrument, day.AddDays(index)));
            }
        }

        _bars = Plan(stocks, day, DayCount);
        var providers = new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([]);
        _preparation = new ReplayPreparation(store, new HistoricalDataService(store, providers, new NoMarketDataCache(), new ReplayClock(_bars.AsOf)));
    }

    [Benchmark(OperationsPerInvoke = TickCount)]
    public Task<long> TradesAndQuotesOfAStock()
        => ReplayAsync(_ticks);

    [Benchmark(OperationsPerInvoke = StockCount * DayCount * BarsPerDay)]
    public Task<long> MinuteBarsOfHundredStocks()
        => ReplayAsync(_bars);

    private static ReplayPlan Plan(IReadOnlyList<SeriesKey> series, DateOnly firstDay, int days)
    {
        var until = DayRange.StartOf(firstDay.AddDays(days));
        return new ReplayPlan(series, TradingSessionSet.Empty, DayRange.StartOf(firstDay), until, until + TimeSpanNs.FromSeconds(86_400));
    }

    private static Bar[] MinutesOf(InstrumentId instrument, DateOnly day)
    {
        var open = DayRange.StartOf(day) + TimeSpanNs.FromSeconds((14 * 3_600) + (30 * 60));
        var price = Price.FromDecimal(250m);
        var bars = new Bar[BarsPerDay];
        for (var minute = 0; minute < bars.Length; minute++)
        {
            bars[minute] = new Bar(instrument, BarPeriod.OneMinute, open + TimeSpanNs.FromSeconds(minute * 60), price, price, price, price, Quantity.FromDecimal(100m));
        }

        return bars;
    }

    private static Task StoreAsync<TEvent>(InMemoryMarketDataStore store, SeriesKey series, DateOnly day, TEvent[] events)
        where TEvent : struct, IMarketDataEvent
    {
        var provenance = new DataProvenance(_source, "generated", DayRange.StartOf(day.AddDays(1)), "1.0.0");
        return store.WriteDayAsync(new HistoryDay<TEvent>(series, day, provenance, isComplete: true, events), CancellationToken.None);
    }

    private async Task<long> ReplayAsync(ReplayPlan plan)
    {
        var result = await _preparation.PrepareAsync(plan, CancellationToken.None);
        if (result.Replay is null)
        {
            throw new InvalidOperationException("The generated history is incomplete.");
        }

        var handler = new CountingHandler();
        await result.Replay.RunAsync(handler, CancellationToken.None);
        return handler.Count;
    }
}
