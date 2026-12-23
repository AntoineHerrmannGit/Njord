using Njord.Backtest.Preparation;
using Njord.Backtest.Replay;
using Njord.Backtest.Results;
using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Trading;
using Njord.Execution.Simulation;
using Njord.Reference.CorporateActions;

namespace Njord.Backtest.Tests.Running;

/// <summary>
/// Backtests in dollars from Monday, December 14th to Monday, December 21st, 2026, on daily bars, without slippage nor
/// commission unless said otherwise.
/// </summary>
internal sealed class BacktestFixture
{
    public static readonly DateOnly Monday = new(2026, 12, 14);
    public static readonly DayRange Period = new(Monday, Monday.AddDays(7));
    public static readonly InstrumentId Share = new(1);
    public static readonly InstrumentId Future = new(2);
    public static readonly InstrumentId StockIndex = new(3);
    public static readonly Currency Usd = new("USD");
    public static readonly MarketDataType Daily = MarketDataType.Bars(BarPeriod.OneDay);
    public static readonly TradingCalendar NewYork = new(
        "NY", "America/New_York", WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(9, 30), new TimeOnly(16, 0))), []);

    private static readonly DataSource _source = new("TEST");
    private static readonly Timestamp _asOf = DayRange.StartOf(Monday.AddDays(20));

    private readonly InMemoryMarketDataStore _store = new();
    private readonly InMemoryCorporateActionStore _corporateActions = new();
    private readonly BacktestPreparation _preparation;

    public BacktestFixture()
    {
        var providers = new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([]);
        var history = new HistoricalDataService(_store, providers, new NoMarketDataCache(), new ReplayClock(_asOf));
        _preparation = new BacktestPreparation(new ReplayPreparation(_store, history), _corporateActions);
    }

    public static SeriesKey Series(InstrumentId instrument, MarketDataType type)
        => new(instrument, type, _source);

    public static Instrument Define(InstrumentId id, InstrumentTerms terms, decimal multiplier = 1m, Currency? currency = null)
    {
        var trading = terms is IndexTerms
            ? null
            : new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), multiplier, NewYork);
        return new Instrument(
            id, $"Instrument {id}", new Venue("XNYS"), currency ?? Usd, QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch), trading, terms);
    }

    public static Instrument ShareInstrument()
        => Define(Share, new EquityTerms(EquityKind.CommonStock));

    /// <summary>A definition where each instrument is priced by its daily bars, watched too.</summary>
    public static BacktestDefinition Definition(params Instrument[] instruments)
        => new()
        {
            Instruments = instruments,
            PriceSeries = instruments.ToDictionary(instrument => instrument.Id, instrument => Series(instrument.Id, Daily)),
            WatchedSeries = instruments.Select(instrument => Series(instrument.Id, Daily)).ToList(),
            Days = Period,
            AsOf = _asOf,
            InitialCash = new Money(100_000m, Usd),
            Commissions = instruments.ToDictionary(instrument => instrument.Id, _ => CommissionSchedule.Free),
            Fills = new FillSettings { SlippageTicks = 0 },
        };

    /// <summary>Stores one daily bar per weekday of the period, flat at each of <paramref name="prices"/>.</summary>
    public async Task StoreDailyAsync(InstrumentId instrument, params decimal[] prices)
    {
        var weekdays = Period.Days.Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday).ToList();
        var bars = prices.Select((price, index) => FlatBar(instrument, BarPeriod.OneDay, DayRange.StartOf(weekdays[index]), price)).ToArray();
        await StoreAsync(Series(instrument, Daily), bars);
    }

    public Task StoreAsync<TEvent>(SeriesKey series, params TEvent[] events)
        where TEvent : struct, IMarketDataEvent
        => StoreAsync(series, Period, events);

    /// <summary>Stores only <paramref name="days"/>, as the loader does for an instrument that did not exist on the others.</summary>
    public async Task StoreAsync<TEvent>(SeriesKey series, DayRange days, params TEvent[] events)
        where TEvent : struct, IMarketDataEvent
    {
        foreach (var day in days.Days)
        {
            var ofDay = events.Where(marketEvent => DayRange.DayOf(marketEvent.EventTime) == day).ToArray();
            var provenance = new DataProvenance(_source, "test", DayRange.StartOf(day.AddDays(1)), "1.0.0");
            await _store.WriteDayAsync(new HistoryDay<TEvent>(series, day, provenance, isComplete: true, ofDay), TestContext.Current.CancellationToken);
        }
    }

    public Task StoreCorporateActionsAsync(params CorporateAction[] actions)
    {
        var entries = actions.Select(action => new CorporateActionEntry(action, CorporateActionEntry.Manual, WithdrawnAt: null)).ToList();
        return _corporateActions.SaveAsync(new CorporateActionBook(actions[0].Instrument, entries, []), TestContext.Current.CancellationToken);
    }

    public static Bar FlatBar(InstrumentId instrument, BarPeriod period, Timestamp start, decimal price)
    {
        var level = Price.FromDecimal(price);
        return new Bar(instrument, period, start, level, level, level, level, Quantity.FromDecimal(1_000m));
    }

    public Task<BacktestPreparationResult> PrepareAsync(BacktestDefinition definition)
        => _preparation.PrepareAsync(definition, TestContext.Current.CancellationToken);

    public async Task<BacktestResult> RunAsync(BacktestDefinition definition, ITradingAgent agent)
    {
        var preparation = await PrepareAsync(definition);
        Assert.Empty(preparation.Problems);
        Assert.Empty(preparation.Missing);
        return await preparation.Backtest!.RunAsync(agent, TestContext.Current.CancellationToken);
    }
}
