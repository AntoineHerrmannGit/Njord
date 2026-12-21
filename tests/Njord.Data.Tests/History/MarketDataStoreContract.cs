using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests.History;

/// <summary>
/// The contract every <see cref="IMarketDataStore"/> fulfils, whatever keeps the data (memory, files, a database):
/// each implementation runs these tests by deriving from this class.
/// </summary>
public abstract class MarketDataStoreContract
{
    private static readonly Timestamp _firstRetrieval = At(Monday, 23, 0);
    private static readonly Timestamp _correction = At(Monday.AddDays(3), 8, 0);

    [Fact]
    public async Task Store_holds_nothing_at_first()
    {
        var store = CreateStore();

        var coverage = await store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);

        Assert.Empty(coverage.Days);
        Assert.Null(await store.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Stored_day_reads_back_with_its_events_and_provenance()
    {
        var store = CreateStore();
        var trades = Trades(Monday, 3);

        await store.WriteDayAsync(CompleteDay(trades, _firstRetrieval), TestContext.Current.CancellationToken);

        var read = await store.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.NotNull(read);
        Assert.Equal(trades, read.Events.ToArray());
        Assert.Equal(RetrievedAt(_firstRetrieval), read.Provenance);
        Assert.True(read.IsComplete);
        var coverage = await store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        Assert.Equal(new StoredDayVersion(Monday, _firstRetrieval, true, 3), coverage.Latest(Monday));
    }

    [Fact]
    public async Task Day_without_events_is_covered()
    {
        var store = CreateStore();

        await store.WriteDayAsync(CompleteDay([], _firstRetrieval), TestContext.Current.CancellationToken);

        var coverage = await store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        Assert.Equal(0, coverage.Latest(Monday)!.EventCount);
        var read = await store.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.True(read!.Events.IsEmpty);
    }

    [Fact]
    public async Task Incomplete_day_is_replaced_without_keeping_its_versions()
    {
        var store = CreateStore();
        await store.WriteDayAsync(Day(Trades(Monday, 1), At(Monday, 15, 0), isComplete: false), TestContext.Current.CancellationToken);

        await store.WriteDayAsync(Day(Trades(Monday, 2), At(Monday, 16, 0), isComplete: false), TestContext.Current.CancellationToken);
        await store.WriteDayAsync(CompleteDay(Trades(Monday, 3), _firstRetrieval), TestContext.Current.CancellationToken);

        var coverage = await store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        var version = Assert.Single(coverage.VersionsOf(Monday));
        Assert.Equal(3, version.EventCount);
        Assert.True(version.IsComplete);
    }

    [Fact]
    public async Task Correction_of_a_complete_day_is_a_new_version_on_top_of_the_old_one()
    {
        var store = CreateStore();
        var original = Trades(Monday, 3);
        var corrected = Trades(Monday, 3, firstPrice: 101m);
        await store.WriteDayAsync(CompleteDay(original, _firstRetrieval), TestContext.Current.CancellationToken);

        await store.WriteDayAsync(CompleteDay(corrected, _correction), TestContext.Current.CancellationToken);

        var coverage = await store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        Assert.Equal([_firstRetrieval, _correction], coverage.VersionsOf(Monday).Select(version => version.KnownSince));
        var latest = await store.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        var beforeCorrection = await store.ReadDayAsync<Trade>(AppleTrades, Monday, _correction - new TimeSpanNs(1), TestContext.Current.CancellationToken);
        Assert.Equal(corrected, latest!.Events.ToArray());
        Assert.Equal(original, beforeCorrection!.Events.ToArray());
    }

    [Fact]
    public async Task Day_is_unknown_as_of_before_its_first_version()
    {
        var store = CreateStore();
        await store.WriteDayAsync(CompleteDay(Trades(Monday, 1), _firstRetrieval), TestContext.Current.CancellationToken);

        var read = await store.ReadDayAsync<Trade>(AppleTrades, Monday, _firstRetrieval - new TimeSpanNs(1), TestContext.Current.CancellationToken);

        Assert.Null(read);
    }

    [Fact]
    public async Task Incomplete_version_cannot_follow_a_complete_one()
    {
        var store = CreateStore();
        await store.WriteDayAsync(CompleteDay(Trades(Monday, 1), _firstRetrieval), TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ArgumentException>(
            () => store.WriteDayAsync(Day(Trades(Monday, 2), _correction, isComplete: false), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Version_not_retrieved_after_the_latest_is_refused()
    {
        var store = CreateStore();
        await store.WriteDayAsync(CompleteDay(Trades(Monday, 1), _correction), TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ArgumentException>(
            () => store.WriteDayAsync(CompleteDay(Trades(Monday, 2), _firstRetrieval), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Series_are_kept_apart()
    {
        var store = CreateStore();
        var otherInstrument = new SeriesKey(new InstrumentId(7), MarketDataType.Trades, Polygon);
        await store.WriteDayAsync(CompleteDay(Trades(Monday, 1), _firstRetrieval), TestContext.Current.CancellationToken);

        var coverage = await store.GetCoverageAsync(otherInstrument, TestContext.Current.CancellationToken);

        Assert.Empty(coverage.Days);
        Assert.Null(await store.ReadDayAsync<Trade>(otherInstrument, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Bars_and_quotes_are_kept_like_trades()
    {
        var store = CreateStore();
        var minuteBars = new SeriesKey(AppleTrades.Instrument, MarketDataType.Bars(BarPeriod.OneMinute), Polygon);
        var quotes = new SeriesKey(AppleTrades.Instrument, MarketDataType.Quotes, Polygon);
        var price = Price.FromDecimal(250m);
        var bar = new Bar(AppleTrades.Instrument, BarPeriod.OneMinute, At(Monday, 14, 30), price, price, price, price, Quantity.FromDecimal(10m));
        var quote = new Quote(AppleTrades.Instrument, At(Monday, 14, 30), At(Monday, 14, 30), price, Quantity.FromDecimal(1m), Price.Undefined, Quantity.Zero);

        await store.WriteDayAsync(new HistoryDay<Bar>(minuteBars, Monday, RetrievedAt(_firstRetrieval), true, new[] { bar }), TestContext.Current.CancellationToken);
        await store.WriteDayAsync(new HistoryDay<Quote>(quotes, Monday, RetrievedAt(_firstRetrieval), true, new[] { quote }), TestContext.Current.CancellationToken);

        var readBar = await store.ReadDayAsync<Bar>(minuteBars, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        var readQuote = await store.ReadDayAsync<Quote>(quotes, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.Equal(bar, Assert.Single(readBar!.Events.ToArray()));
        Assert.Equal(quote, Assert.Single(readQuote!.Events.ToArray()));
    }

    [Fact]
    public async Task Every_series_stored_is_listed()
    {
        var store = CreateStore();
        var minuteBars = new SeriesKey(new InstrumentId(7), MarketDataType.Bars(BarPeriod.OneMinute), Polygon);
        var price = Price.FromDecimal(250m);
        var bar = new Bar(minuteBars.Instrument, BarPeriod.OneMinute, At(Monday, 14, 30), price, price, price, price, Quantity.FromDecimal(10m));
        Assert.Empty(await store.ListSeriesAsync(TestContext.Current.CancellationToken));

        await store.WriteDayAsync(CompleteDay(Trades(Monday, 1), _firstRetrieval), TestContext.Current.CancellationToken);
        await store.WriteDayAsync(new HistoryDay<Bar>(minuteBars, Monday, RetrievedAt(_firstRetrieval), true, new[] { bar }), TestContext.Current.CancellationToken);

        var listed = await store.ListSeriesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, listed.Count);
        Assert.Contains(AppleTrades, listed);
        Assert.Contains(minuteBars, listed);
    }

    /// <summary>A new, empty store of the implementation under test.</summary>
    protected abstract IMarketDataStore CreateStore();

    private static HistoryDay<Trade> CompleteDay(Trade[] trades, Timestamp retrievedAt)
        => Day(trades, retrievedAt, isComplete: true);

    private static HistoryDay<Trade> Day(Trade[] trades, Timestamp retrievedAt, bool isComplete)
        => new(AppleTrades, Monday, RetrievedAt(retrievedAt), isComplete, trades);
}
