using Njord.Composition;
using Njord.Connector.Massive;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Reference;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// On the free plan of Massive, minute bars of a week come in a single call, are kept, and a missing key is said plainly.
/// </summary>
public sealed class MassiveHistoryTests : IDisposable
{
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly InstrumentId _apple = new(1842);
    private static readonly InstrumentId _gold = new(2025);
    private static readonly SeriesKey _appleMinutes = new(_apple, MarketDataType.Bars(BarPeriod.OneMinute), _massive);
    private static readonly DateOnly _monday = new(2026, 12, 14);
    private static readonly DateOnly _friday = new(2026, 12, 18);

    private readonly ReplayClock _clock = new(DayRange.StartOf(_friday.AddDays(1)) + TimeSpanNs.FromSeconds(9 * 3_600));
    private readonly MassiveStub _stub = new();
    private readonly KeyRing _keys = new();
    private readonly HttpClient _http;
    private readonly InstrumentReference _reference;
    private readonly HistoricalDataService _history;

    public MassiveHistoryTests()
    {
        _http = new HttpClient(_stub);
        _reference = new InstrumentReference(new InMemoryReferenceDataStore([ReferenceSamples.Apple(_apple, "AAPL"), ReferenceSamples.GoldApril2025(_gold)]));
        var codes = new ReferenceProviderCodes(_reference);
        var massive = new MassiveHistoricalDataProvider(new MassiveConnection(_http, MassiveOptions.FreePlan, _keys, _clock), codes);
        _history = new HistoricalDataService(new InMemoryMarketDataStore(), new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([massive]), new NoMarketDataCache(), _clock);
    }

    public void Dispose()
    {
        _http.Dispose();
        _reference.Dispose();
    }

    [Fact]
    public async Task Week_of_minute_bars_costs_one_call_of_the_five_a_minute_allowed()
    {
        // Given a key of the free plan, and Apple's opening bar published every day of the week
        _keys.Add("massive.api_key", "free-plan-key");
        foreach (var day in new DayRange(_monday, _friday).Days)
        {
            _stub.PublishBar((DayRange.StartOf(day) + TimeSpanNs.FromSeconds((14 * 3_600) + (30 * 60))).Nanoseconds / 1_000_000, 250m);
        }

        // When a researcher reads the week twice on Saturday morning
        var first = await ReadBarsAsync();
        var second = await ReadBarsAsync();

        // Then the week came in one call, and the second reading came from the history
        Assert.Equal(5, first.Count);
        Assert.Equal(first, second);
        Assert.Equal(Price.FromDecimal(250m), first[0].Close);
        Assert.Equal(1, _stub.Calls);
    }

    [Fact]
    public async Task Missing_key_is_said_and_costs_nothing()
    {
        // Given no Massive key in the secrets of the desk

        // When the week is asked for
        var result = await _history.GetAsync<Bar>(
            _appleMinutes, DayRange.StartOf(_monday), DayRange.StartOf(_friday.AddDays(1)), TestContext.Current.CancellationToken);

        // Then the reading fails because of the key, naming the secret to add, and Massive was not called
        Assert.Equal(HistoryFailureReason.ProviderFailed, result.Failure!.Reason);
        Assert.Equal(ProviderFailureReason.Unauthorized, result.Failure.ProviderFailure!.Reason);
        Assert.Contains("massive.api_key", result.Failure.ProviderFailure.Message, StringComparison.Ordinal);
        Assert.Equal(0, _stub.Calls);
    }

    [Fact]
    public async Task Bars_of_a_future_come_from_the_futures_market_not_from_the_shares()
    {
        // Given the gold future of April 2025, traded on March 10th, 2025, and nothing under its ticker among the shares
        _keys.Add("massive.api_key", "free-plan-key");
        var day = new DateOnly(2025, 3, 10);
        _stub.PublishFutureBar(DayRange.StartOf(day) + TimeSpanNs.FromSeconds(14 * 3_600), 2904.2m, 412);

        // When a researcher reads its minute bars of the day
        var goldMinutes = new SeriesKey(_gold, MarketDataType.Bars(BarPeriod.OneMinute), _massive);
        var result = await _history.GetAsync<Bar>(goldMinutes, DayRange.StartOf(day), DayRange.StartOf(day.AddDays(1)), TestContext.Current.CancellationToken);

        // Then the bar is there, with its volume in contracts: the day is not taken for an empty one
        Assert.True(result.IsSuccess, result.Failure?.ProviderFailure?.Message);
        var bars = new List<Bar>();
        await foreach (var stored in result.Days.WithCancellation(TestContext.Current.CancellationToken))
        {
            bars.AddRange(stored.Events.ToArray());
        }

        var bar = Assert.Single(bars);
        Assert.Equal(Price.FromDecimal(2904.2m), bar.Close);
        Assert.Equal(Quantity.FromDecimal(412m), bar.Volume);
        Assert.Equal(["GCJ5"], _stub.Tickers);
    }

    private async Task<List<Bar>> ReadBarsAsync()
    {
        var result = await _history.GetAsync<Bar>(
            _appleMinutes, DayRange.StartOf(_monday), DayRange.StartOf(_friday.AddDays(1)), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, result.Failure?.ProviderFailure?.Message);
        var bars = new List<Bar>();
        await foreach (var day in result.Days.WithCancellation(TestContext.Current.CancellationToken))
        {
            bars.AddRange(day.Events.ToArray());
        }

        return bars;
    }
}
