using Njord.Backtest.Replay;
using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Backtest.Tests.Replay;

/// <summary>A history in memory and the preparation of its replays, over December 14th and 15th, 2026.</summary>
internal sealed class ReplayFixture
{
    public static readonly DateOnly Monday = new(2026, 12, 14);
    public static readonly DateOnly Tuesday = new(2026, 12, 15);
    public static readonly Timestamp Later = At(Monday.AddDays(7), "00:00:00");

    private static readonly DataSource _source = new("TEST");

    public ReplayFixture()
    {
        var providers = new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([]);
        Preparation = new ReplayPreparation(Store, new HistoricalDataService(Store, providers, new NoMarketDataCache(), new ReplayClock(Later)));
    }

    public InMemoryMarketDataStore Store { get; } = new();

    public ReplayPreparation Preparation { get; }

    public static Timestamp At(DateOnly day, string time)
        => Timestamp.FromDateTime(day.ToDateTime(TimeOnly.ParseExact(time, "HH:mm:ss", null), DateTimeKind.Utc));

    public static SeriesKey Series(int instrument, MarketDataType type)
        => new(new InstrumentId(instrument), type, _source);

    public static Bar Bar(int instrument, BarPeriod period, Timestamp start, decimal price)
    {
        var level = Price.FromDecimal(price);
        return new Bar(new InstrumentId(instrument), period, start, level, level, level, level, Quantity.FromDecimal(1m));
    }

    public static Trade Trade(int instrument, Timestamp time, decimal price, double secondsLate = 0)
        => new(new InstrumentId(instrument), time, time + new TimeSpanNs((long)(secondsLate * 1e9)), Price.FromDecimal(price), Quantity.FromDecimal(1m));

    public static Quote Quote(int instrument, Timestamp time, decimal bid)
        => new(new InstrumentId(instrument), time, time, Price.FromDecimal(bid), Quantity.FromDecimal(1m), Price.Undefined, Quantity.Zero);

    public static ReplayPlan Plan(params SeriesKey[] series)
        => Plan(TradingSessionSet.Empty, series);

    public static ReplayPlan Plan(TradingSessionSet sessions, params SeriesKey[] series)
        => new(series, sessions, DayRange.StartOf(Monday), DayRange.StartOf(Tuesday.AddDays(1)), Later);

    /// <summary>Stores <paramref name="events"/> as the complete history of both days.</summary>
    public async Task<SeriesKey> StoreAsync<TEvent>(SeriesKey series, params TEvent[] events)
        where TEvent : struct, IMarketDataEvent
    {
        foreach (var day in new[] { Monday, Tuesday })
        {
            var ofDay = events.Where(marketEvent => DayRange.DayOf(marketEvent.EventTime) == day).ToArray();
            await StoreDayAsync(series, day, isComplete: true, ofDay);
        }

        return series;
    }

    public Task StoreDayAsync<TEvent>(SeriesKey series, DateOnly day, bool isComplete, params TEvent[] events)
        where TEvent : struct, IMarketDataEvent
    {
        var provenance = new DataProvenance(_source, "test", At(day.AddDays(1), "06:00:00"), "1.0.0");
        return Store.WriteDayAsync(new HistoryDay<TEvent>(series, day, provenance, isComplete, events), TestContext.Current.CancellationToken);
    }

    public async Task<MarketReplay> PrepareAsync(ReplayPlan plan)
    {
        var result = await Preparation.PrepareAsync(plan, TestContext.Current.CancellationToken);
        Assert.Empty(result.Missing);
        return result.Replay!;
    }

    public async Task<List<string>> ReplayAsync(ReplayPlan plan)
    {
        var replay = await PrepareAsync(plan);
        var handler = new RecordingHandler(replay.Clock);
        await replay.RunAsync(handler, TestContext.Current.CancellationToken);
        return handler.Lines;
    }
}
