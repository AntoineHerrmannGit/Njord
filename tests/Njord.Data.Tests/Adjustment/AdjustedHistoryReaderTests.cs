using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Adjustment;
using Njord.Data.History;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Reference;
using Njord.Reference.CorporateActions;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests.Adjustment;

public sealed class AdjustedHistoryReaderTests : IDisposable
{
    private static readonly InstrumentId _apple = AppleTrades.Instrument;
    private static readonly DateOnly _tuesday = Monday.AddDays(1);
    private static readonly DateOnly _wednesday = Monday.AddDays(2);

    private readonly ReplayClock _clock = new(At(_wednesday.AddDays(1), 9, 0));
    private readonly InMemoryMarketDataStore _store = new();
    private readonly InMemoryCorporateActionStore _actions = new();
    private ServiceProvider? _container;

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
        => _container?.Dispose();

    [Fact]
    public async Task Split_adjusts_prices_and_sizes_before_it_up_to_the_last_evening_in_New_York()
    {
        // The last trade before the split is made on Monday evening in New York, already Tuesday in UTC.
        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 400m));
        await StoreAsync(_tuesday, TradeAt(At(_tuesday, 0, 30), 404m), TradeAt(At(_tuesday, 15, 0), 102m));
        await RecordAsync(FourForOne(_tuesday));

        var result = await ReadAsync(Monday, _tuesday, PriceAdjustment.Capital);

        var trades = await EventsAsync(result);
        Assert.Equal([100m, 101m, 102m], trades.Select(trade => trade.Price.ToDecimal()));
        Assert.Equal([40m, 40m, 10m], trades.Select(trade => trade.Size.ToDecimal()));
        Assert.Equal(_tuesday, result.ReferenceDay);
        Assert.Equal(_clock.Now, result.ActionsCheckedAt);
    }

    [Fact]
    public async Task Dividend_counts_for_a_total_return_only_and_leaves_the_sizes()
    {
        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 90m), TradeAt(At(Monday, 20, 0), 100m));
        await StoreAsync(_tuesday, TradeAt(At(_tuesday, 15, 0), 98m));
        await RecordAsync(Dividend(_tuesday, 2m));

        var capital = await EventsAsync(await ReadAsync(Monday, _tuesday, PriceAdjustment.Capital));
        var total = await EventsAsync(await ReadAsync(Monday, _tuesday, PriceAdjustment.TotalReturn));

        Assert.Equal([90m, 100m, 98m], capital.Select(trade => trade.Price.ToDecimal()));
        Assert.Equal([88.2m, 98m, 98m], total.Select(trade => trade.Price.ToDecimal()));
        Assert.All(total, trade => Assert.Equal(10m, trade.Size.ToDecimal()));
    }

    [Fact]
    public async Task Raw_prices_are_read_as_traded()
    {
        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 400m));
        await StoreAsync(_tuesday, TradeAt(At(_tuesday, 15, 0), 100m));
        await RecordAsync(FourForOne(_tuesday));

        var result = await ReadAsync(Monday, _tuesday, PriceAdjustment.Raw);

        Assert.Equal([400m, 100m], (await EventsAsync(result)).Select(trade => trade.Price.ToDecimal()));
        await Assert.ThrowsAsync<ArgumentException>(() => ReadAsync(Monday, _tuesday, PriceAdjustment.None));
    }

    [Fact]
    public async Task Split_after_the_last_price_changes_nothing_unless_a_later_reference_day_is_asked()
    {
        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 400m));
        await StoreAsync(_tuesday);
        await RecordAsync(FourForOne(_tuesday));

        var last = await ReadAsync(Monday, _tuesday, PriceAdjustment.Capital);
        var later = await ReadAsync(Monday, _tuesday, PriceAdjustment.Capital, _tuesday);

        Assert.Equal(Monday, last.ReferenceDay);
        Assert.Equal(400m, Assert.Single(await EventsAsync(last)).Price.ToDecimal());
        Assert.Equal(100m, Assert.Single(await EventsAsync(later)).Price.ToDecimal());
    }

    [Fact]
    public async Task Earlier_reference_day_adjusts_the_later_prices_the_other_way()
    {
        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 400m));
        await StoreAsync(_tuesday, TradeAt(At(_tuesday, 15, 0), 101m));
        await RecordAsync(FourForOne(_tuesday));

        var trades = await EventsAsync(await ReadAsync(Monday, _tuesday, PriceAdjustment.Capital, Monday));

        Assert.Equal([400m, 404m], trades.Select(trade => trade.Price.ToDecimal()));
        Assert.Equal([10m, 2.5m], trades.Select(trade => trade.Size.ToDecimal()));
    }

    [Fact]
    public async Task Close_before_a_dividend_is_found_over_empty_days_but_not_over_missing_ones()
    {
        // Tuesday is empty in the store; the day before Monday was never stored.
        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 100m));
        await StoreAsync(_tuesday);
        await StoreAsync(_wednesday, TradeAt(At(_wednesday, 0, 30), 100m), TradeAt(At(_wednesday, 15, 0), 98m));
        await RecordAsync(Dividend(_wednesday, 2m), Dividend(Monday, 1m));

        var result = await ReadAsync(Monday, _wednesday, PriceAdjustment.TotalReturn);

        Assert.Equal([98m, 98m, 98m], (await EventsAsync(result)).Select(trade => trade.Price.ToDecimal()));
        Assert.Equal(Monday, Assert.Single(result.SkippedActions).ExDate);
        Assert.Equal(_wednesday, Assert.Single(result.AppliedFactors).ExDate);
    }

    [Fact]
    public async Task Reading_as_of_the_past_ignores_the_actions_recorded_since()
    {
        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 400m));
        await StoreAsync(_tuesday, TradeAt(At(_tuesday, 15, 0), 100m));
        var before = _clock.Now;
        _clock.TryAdvanceTo(_clock.Now + TimeSpanNs.FromSeconds(60));
        await RecordAsync(FourForOne(_tuesday));

        var result = await Reader().GetAsOfAsync<Trade>(
            AppleTrades, DayRange.StartOf(Monday), DayRange.StartOf(_wednesday), before, PriceAdjustment.Capital, null, Cancellation);

        Assert.Equal([400m, 100m], (await EventsAsync(result)).Select(trade => trade.Price.ToDecimal()));
    }

    [Fact]
    public async Task Missing_history_and_a_market_without_time_zone_are_told()
    {
        var missing = await ReadAsync(Monday, Monday, PriceAdjustment.Capital);
        Assert.Equal(HistoryFailureReason.NoProvider, missing.Failure!.Reason);

        await StoreAsync(Monday, TradeAt(At(Monday, 15, 0), 400m));
        _container!.Dispose();
        _container = Compose([]);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(Monday, Monday, PriceAdjustment.Capital));
        Assert.Contains("Njord:Data:MarketTimeZones:US", exception.Message, StringComparison.Ordinal);
    }

    private static Trade TradeAt(Timestamp time, decimal price)
        => new(_apple, time, time, Price.FromDecimal(price), Quantity.FromDecimal(10m));

    private static async Task<List<Trade>> EventsAsync(AdjustedHistoryResult<Trade> result)
    {
        Assert.True(result.IsSuccess);
        return await HistoryReading.ReadEventsAsync(new HistoryResult<Trade>(result.Days));
    }

    private Split FourForOne(DateOnly day)
        => new(_apple, day, _clock.Now, new ShareRatio(4, 1));

    private CashDividend Dividend(DateOnly day, decimal amount)
        => new(_apple, day, _clock.Now, new Money(amount, new Currency("USD")), day);

    private Task StoreAsync(DateOnly day, params Trade[] trades)
    {
        var provenance = RetrievedAt(_clock.Now - TimeSpanNs.FromSeconds(1));
        return _store.WriteDayAsync(new HistoryDay<Trade>(AppleTrades, day, provenance, true, trades), Cancellation);
    }

    private Task RecordAsync(params CorporateAction[] actions)
    {
        var entries = actions.Select(action => new CorporateActionEntry(action, Polygon, null)).ToList();
        return _actions.SaveAsync(new CorporateActionBook(_apple, entries, [new CorporateActionCheck(Polygon, _clock.Now)]), Cancellation);
    }

    private Task<AdjustedHistoryResult<Trade>> ReadAsync(DateOnly first, DateOnly last, PriceAdjustment adjustment, DateOnly? referenceDay = null)
        => Reader().GetAsync<Trade>(AppleTrades, DayRange.StartOf(first), DayRange.StartOf(last.AddDays(1)), adjustment, referenceDay, Cancellation);

    private AdjustedHistoryReader Reader()
    {
        _container ??= Compose([new KeyValuePair<string, string?>("MarketTimeZones:US", "America/New_York")]);
        return _container.GetRequiredService<AdjustedHistoryReader>();
    }

    private ServiceProvider Compose(IEnumerable<KeyValuePair<string, string?>> settings)
    {
        var symbol = NjordSymbol.Parse("EQ:AAPL.US").ToIdentifier();
        var entry = new InstrumentEntry(_apple, "Apple Inc.", [new IdentifierMapping(_apple, symbol, ValidityPeriod.Since(Timestamp.UnixEpoch))]);
        var services = new ServiceCollection();
        services.AddSingleton<IMarketDataStore>(_store);
        services.AddSingleton<ICorporateActionStore>(_actions);
        services.AddSingleton<IReferenceDataStore>(new InMemoryReferenceDataStore([entry]));
        services.AddSingleton<IClock>(_clock);
        services.AddInstrumentReference();
        services.AddMarketDataHistory(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services.BuildServiceProvider();
    }
}
