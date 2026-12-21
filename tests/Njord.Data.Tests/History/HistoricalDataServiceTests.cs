using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Data.Tests.Fakes;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using static Njord.Data.Tests.HistoryReading;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests.History;

public sealed class HistoricalDataServiceTests
{
    private static readonly TimeSpanNs _settlingDelay = TimeSpanNs.FromSeconds(4 * 3_600);
    private static readonly Timestamp _fridayEvening = At(Monday.AddDays(4), 20, 0);

    private readonly ReplayClock _clock = new(_fridayEvening);
    private readonly InMemoryMarketDataStore _store = new();
    private readonly FakeHistoricalDataProvider _provider;
    private readonly HistoricalDataService _service;

    public HistoricalDataServiceTests()
    {
        _provider = new FakeHistoricalDataProvider(_clock, Polygon, _settlingDelay);
        _service = new HistoricalDataService(_store, new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([_provider]), new NoMarketDataCache(), _clock);
    }

    #region Downloading missing days

    [Fact]
    public async Task Complete_days_are_downloaded_once()
    {
        _provider.Publish(Monday, Trades(Monday, 5));

        var first = await GetTradesAsync(Monday, Monday.AddDays(2));
        Advance(TimeSpanNs.FromSeconds(60));
        var second = await GetTradesAsync(Monday, Monday.AddDays(2));

        Assert.Equal([new DayRange(Monday, Monday.AddDays(2))], _provider.Calls);
        Assert.Equal(5, (await ReadEventsAsync(first)).Count);
        Assert.Equal(5, (await ReadEventsAsync(second)).Count);
    }

    [Fact]
    public async Task Only_the_missing_days_are_downloaded()
    {
        await GetTradesAsync(Monday.AddDays(1), Monday.AddDays(1));
        await GetTradesAsync(Monday.AddDays(3), Monday.AddDays(3));
        Advance(TimeSpanNs.FromSeconds(60));

        await GetTradesAsync(Monday, Monday.AddDays(3));

        Assert.Equal(
            [
                new DayRange(Monday.AddDays(1), Monday.AddDays(1)),
                new DayRange(Monday.AddDays(3), Monday.AddDays(3)),
                new DayRange(Monday, Monday),
                new DayRange(Monday.AddDays(2), Monday.AddDays(2)),
            ],
            _provider.Calls);
    }

    [Fact]
    public async Task Day_not_settled_is_kept_incomplete_and_downloaded_again_until_it_is()
    {
        var thursday = Monday.AddDays(3);
        var friday = Monday.AddDays(4);

        await GetTradesAsync(thursday, friday);
        Advance(TimeSpanNs.FromSeconds(60));
        await GetTradesAsync(thursday, friday);
        _clock.TryAdvanceTo(DayRange.StartOf(friday.AddDays(1)) + _settlingDelay);
        await GetTradesAsync(thursday, friday);
        Advance(TimeSpanNs.FromSeconds(60));
        await GetTradesAsync(thursday, friday);

        Assert.Equal(
            [new DayRange(thursday, friday), new DayRange(friday, friday), new DayRange(friday, friday)],
            _provider.Calls);
        var coverage = await _store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        Assert.True(coverage.Latest(friday)!.IsComplete);
        Assert.Single(coverage.VersionsOf(friday));
    }

    [Fact]
    public async Task Days_not_started_are_neither_downloaded_nor_returned()
    {
        var friday = Monday.AddDays(4);

        var result = await GetTradesAsync(friday, friday.AddDays(3));

        Assert.Equal([new DayRange(friday, friday)], _provider.Calls);
        Assert.Equal([friday], (await ReadDaysAsync(result)).Select(day => day.Day));
    }

    [Fact]
    public async Task Events_are_trimmed_to_the_period_asked_for()
    {
        var trades = Trades(Monday, 10);
        _provider.Publish(Monday, trades);
        var open = At(Monday, 14, 30);

        var result = await _service.GetAsync<Trade>(
            AppleTrades, open + TimeSpanNs.FromSeconds(2), open + TimeSpanNs.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(trades[2..5], await ReadEventsAsync(result));
    }

    [Fact]
    public async Task Provider_failure_keeps_the_days_already_downloaded()
    {
        await GetTradesAsync(Monday.AddDays(1), Monday.AddDays(1));
        _provider.FailWith = new ProviderFailure(ProviderFailureReason.RateLimited, "Too many calls.");

        var result = await GetTradesAsync(Monday, Monday.AddDays(2));

        Assert.False(result.IsSuccess);
        Assert.Equal(HistoryFailureReason.ProviderFailed, result.Failure!.Reason);
        Assert.Equal(new DayRange(Monday, Monday), result.Failure.Days);
        Assert.Equal(ProviderFailureReason.RateLimited, result.Failure.ProviderFailure!.Reason);
        Assert.Empty(await ReadDaysAsync(result));
        var coverage = await _store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        Assert.NotNull(coverage.Latest(Monday.AddDays(1)));
    }

    [Fact]
    public async Task Missing_days_of_a_source_without_provider_cannot_be_had()
    {
        var csv = new SeriesKey(AppleTrades.Instrument, MarketDataType.Trades, new DataSource("CSV"));

        var result = await _service.GetAsync<Trade>(
            csv, DayRange.StartOf(Monday), DayRange.StartOf(Monday.AddDays(2)), TestContext.Current.CancellationToken);

        Assert.Equal(HistoryFailureReason.NoProvider, result.Failure!.Reason);
        Assert.Equal(new DayRange(Monday, Monday.AddDays(1)), result.Failure.Days);
    }

    [Fact]
    public async Task Provider_that_skips_a_day_breaks_its_contract()
    {
        _provider.DropsLastDay = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => GetTradesAsync(Monday, Monday.AddDays(1)));
    }

    [Fact]
    public async Task Simultaneous_requests_download_a_day_once()
    {
        var requests = Enumerable.Range(0, 8).Select(_ => GetTradesAsync(Monday, Monday.AddDays(1)));

        await Task.WhenAll(requests);

        Assert.Single(_provider.Calls);
    }

    [Fact]
    public void Two_providers_of_one_source_are_refused()
    {
        var twin = new FakeHistoricalDataProvider(_clock, Polygon, _settlingDelay);

        Assert.Throws<ArgumentException>(() => new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([_provider, twin]));
    }

    #endregion

    #region Loading day by day

    [Fact]
    public async Task Load_tells_each_day_as_soon_as_it_can_be_read()
    {
        var tuesday = Monday.AddDays(1);
        _provider.Publish(Monday, Trades(Monday, 2));
        _provider.Publish(tuesday, Trades(tuesday, 3));
        await GetTradesAsync(Monday, Monday);
        Advance(TimeSpanNs.FromSeconds(60));
        var ready = new List<ReadyDay>();

        var failure = await LoadTradesAsync(Monday, Monday.AddDays(2), ready);

        Assert.Null(failure);
        Assert.Equal(
            [
                new ReadyDay(Monday, 2, true, false),
                new ReadyDay(tuesday, 3, true, true),
                new ReadyDay(Monday.AddDays(2), 0, true, true),
            ],
            ready);
        Assert.Equal([new DayRange(Monday, Monday), new DayRange(tuesday, Monday.AddDays(2))], _provider.Calls);
    }

    [Fact]
    public async Task Load_leaves_out_the_days_not_started_and_tells_those_not_settled_as_incomplete()
    {
        var friday = Monday.AddDays(4);
        var ready = new List<ReadyDay>();

        var failure = await LoadTradesAsync(friday, friday.AddDays(2), ready);

        Assert.Null(failure);
        Assert.Equal([new ReadyDay(friday, 0, false, true)], ready);
    }

    [Fact]
    public async Task Load_that_fails_tells_only_the_days_ready_before()
    {
        _provider.Publish(Monday, Trades(Monday, 2));
        await GetTradesAsync(Monday, Monday);
        _provider.FailWith = new ProviderFailure(ProviderFailureReason.RateLimited, "Too many calls.");
        var ready = new List<ReadyDay>();

        var failure = await LoadTradesAsync(Monday, Monday.AddDays(1), ready);

        Assert.Equal(HistoryFailureReason.ProviderFailed, failure!.Reason);
        Assert.Equal(new DayRange(Monday.AddDays(1), Monday.AddDays(1)), failure.Days);
        Assert.Equal([new ReadyDay(Monday, 2, true, false)], ready);
    }

    #endregion

    #region Reading as of the past and corrections

    [Fact]
    public async Task Correction_is_recorded_as_a_new_version_and_the_past_reading_is_kept()
    {
        _provider.Publish(Monday, Trades(Monday, 3));
        await GetTradesAsync(Monday, Monday);
        var beforeCorrection = _clock.Now;
        Advance(TimeSpanNs.FromSeconds(3_600));
        var corrected = Trades(Monday, 3, firstPrice: 99m);
        _provider.Publish(Monday, corrected);

        var refresh = await _service.RefreshAsync<Trade>(AppleTrades, new DayRange(Monday, Monday), TestContext.Current.CancellationToken);

        Assert.Equal(new RefreshResult(1, 0, null), refresh);
        Assert.Equal(corrected, await ReadEventsAsync(await GetTradesAsync(Monday, Monday)));
        var past = await _service.GetAsOfAsync<Trade>(
            AppleTrades, DayRange.StartOf(Monday), DayRange.StartOf(Monday.AddDays(1)), beforeCorrection, TestContext.Current.CancellationToken);
        Assert.Equal(Trades(Monday, 3), await ReadEventsAsync(past));
    }

    [Fact]
    public async Task Refresh_without_change_adds_no_version()
    {
        _provider.Publish(Monday, Trades(Monday, 3));
        await GetTradesAsync(Monday, Monday);
        Advance(TimeSpanNs.FromSeconds(60));

        var refresh = await _service.RefreshAsync<Trade>(AppleTrades, new DayRange(Monday, Monday), TestContext.Current.CancellationToken);

        Assert.Equal(new RefreshResult(0, 1, null), refresh);
        var coverage = await _store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        Assert.Single(coverage.VersionsOf(Monday));
    }

    [Fact]
    public async Task Refresh_leaves_missing_and_incomplete_days_alone()
    {
        var friday = Monday.AddDays(4);
        await GetTradesAsync(friday, friday);
        Advance(TimeSpanNs.FromSeconds(60));

        var refresh = await _service.RefreshAsync<Trade>(AppleTrades, new DayRange(Monday, friday), TestContext.Current.CancellationToken);

        Assert.Equal(new RefreshResult(0, 0, null), refresh);
        Assert.Single(_provider.Calls);
    }

    [Fact]
    public async Task Reading_as_of_before_a_day_was_known_fails_without_downloading()
    {
        var asOf = _clock.Now;
        Advance(TimeSpanNs.FromSeconds(60));
        await GetTradesAsync(Monday, Monday);

        var past = await _service.GetAsOfAsync<Trade>(
            AppleTrades, DayRange.StartOf(Monday), DayRange.StartOf(Monday.AddDays(2)), asOf, TestContext.Current.CancellationToken);

        Assert.Equal(HistoryFailureReason.NotKnownAsOf, past.Failure!.Reason);
        Assert.Equal(new DayRange(Monday, Monday.AddDays(1)), past.Failure.Days);
        Assert.Single(_provider.Calls);
    }

    #endregion

    #region Cache

    [Fact]
    public async Task Complete_days_are_read_once_then_served_by_the_cache()
    {
        var cache = new DictionaryMarketDataCache();
        var service = new HistoricalDataService(_store, new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([_provider]), cache, _clock);
        var friday = Monday.AddDays(4);
        _provider.Publish(Monday, Trades(Monday, 2));

        await ReadDaysAsync(await service.GetAsync<Trade>(AppleTrades, DayRange.StartOf(Monday), DayRange.StartOf(friday.AddDays(1)), TestContext.Current.CancellationToken));
        Advance(TimeSpanNs.FromSeconds(60));
        var again = await service.GetAsync<Trade>(AppleTrades, DayRange.StartOf(Monday), DayRange.StartOf(friday.AddDays(1)), TestContext.Current.CancellationToken);
        var days = await ReadDaysAsync(again);

        Assert.Equal(4, cache.Kept);
        Assert.Equal(4, cache.Hits);
        Assert.Equal(5, days.Count);
        Assert.Equal(2, days[0].Events.Length);
    }

    #endregion

    private Task<HistoryFailure?> LoadTradesAsync(DateOnly first, DateOnly last, List<ReadyDay> ready)
        => _service.LoadAsync<Trade>(
            AppleTrades,
            new DayRange(first, last),
            (day, _) =>
            {
                ready.Add(day);
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

    private Task<HistoryResult<Trade>> GetTradesAsync(DateOnly first, DateOnly last)
        => _service.GetAsync<Trade>(
            AppleTrades, DayRange.StartOf(first), DayRange.StartOf(last.AddDays(1)), TestContext.Current.CancellationToken);

    private void Advance(TimeSpanNs duration)
        => _clock.TryAdvanceTo(_clock.Now + duration);
}
