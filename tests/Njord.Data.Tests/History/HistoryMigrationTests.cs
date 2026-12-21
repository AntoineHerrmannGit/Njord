using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests.History;

public sealed class HistoryMigrationTests
{
    private static readonly SeriesKey _appleMinutes = new(AppleTrades.Instrument, MarketDataType.Bars(BarPeriod.OneMinute), Polygon);
    private static readonly Timestamp _firstRetrieval = At(Monday, 23, 0);
    private static readonly Timestamp _correction = At(Monday.AddDays(3), 8, 0);

    private readonly InMemoryMarketDataStore _source = new();
    private readonly InMemoryMarketDataStore _target = new();
    private readonly List<MigratedSeries> _told = [];

    [Fact]
    public async Task Every_series_is_copied_with_every_version_and_its_provenance()
    {
        await _source.WriteDayAsync(TradesDay(Monday, 3, _firstRetrieval, isComplete: true), TestContext.Current.CancellationToken);
        await _source.WriteDayAsync(TradesDay(Monday, 4, _correction, isComplete: true), TestContext.Current.CancellationToken);
        await _source.WriteDayAsync(TradesDay(Monday.AddDays(1), 2, _correction, isComplete: false), TestContext.Current.CancellationToken);
        await _source.WriteDayAsync(MinuteBarDay(_firstRetrieval), TestContext.Current.CancellationToken);

        var copied = await CopyAllAsync();

        Assert.Equal(
            [new MigratedSeries(AppleTrades, 3, 0, 0), new MigratedSeries(_appleMinutes, 1, 0, 0)],
            copied.OrderBy(series => series.Series.Type.Kind));
        Assert.Equal(copied, _told);
        var original = await _target.ReadDayAsync<Trade>(AppleTrades, Monday, _firstRetrieval, TestContext.Current.CancellationToken);
        var corrected = await _target.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        var incomplete = await _target.ReadDayAsync<Trade>(AppleTrades, Monday.AddDays(1), Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.Equal(Trades(Monday, 3), original!.Events.ToArray());
        Assert.Equal(RetrievedAt(_firstRetrieval), original.Provenance);
        Assert.Equal(Trades(Monday, 4), corrected!.Events.ToArray());
        Assert.False(incomplete!.IsComplete);
        Assert.Single((await _target.ReadDayAsync<Bar>(_appleMinutes, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken))!.Events.ToArray());
    }

    [Fact]
    public async Task Running_the_copy_again_copies_only_what_was_added_since()
    {
        await _source.WriteDayAsync(TradesDay(Monday, 3, _firstRetrieval, isComplete: true), TestContext.Current.CancellationToken);
        await CopyAllAsync();
        await _source.WriteDayAsync(TradesDay(Monday, 4, _correction, isComplete: true), TestContext.Current.CancellationToken);

        var copied = await CopyAllAsync();

        Assert.Equal([new MigratedSeries(AppleTrades, 1, 1, 0)], copied);
        var coverage = await _target.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        Assert.Equal(2, coverage.VersionsOf(Monday).Count);
    }

    [Fact]
    public async Task Version_older_than_what_the_target_holds_is_left_out()
    {
        await _source.WriteDayAsync(TradesDay(Monday, 3, _firstRetrieval, isComplete: true), TestContext.Current.CancellationToken);
        await _target.WriteDayAsync(TradesDay(Monday, 5, _correction, isComplete: true), TestContext.Current.CancellationToken);

        var copied = await CopyAllAsync();

        Assert.Equal([new MigratedSeries(AppleTrades, 0, 0, 1)], copied);
        var kept = await _target.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.Equal(5, kept!.Events.Length);
    }

    [Fact]
    public async Task Incomplete_version_does_not_follow_a_complete_one_of_the_target()
    {
        await _source.WriteDayAsync(TradesDay(Monday, 3, _correction, isComplete: false), TestContext.Current.CancellationToken);
        await _target.WriteDayAsync(TradesDay(Monday, 5, _firstRetrieval, isComplete: true), TestContext.Current.CancellationToken);

        var copied = await CopyAllAsync();

        Assert.Equal([new MigratedSeries(AppleTrades, 0, 0, 1)], copied);
    }

    [Fact]
    public async Task Empty_source_copies_nothing()
    {
        var copied = await CopyAllAsync();

        Assert.Empty(copied);
        Assert.Empty(await _target.ListSeriesAsync(TestContext.Current.CancellationToken));
    }

    private Task<IReadOnlyList<MigratedSeries>> CopyAllAsync()
        => new HistoryMigration(_source, _target).CopyAllAsync(_told.Add, TestContext.Current.CancellationToken);

    private static HistoryDay<Trade> TradesDay(DateOnly day, int count, Timestamp retrievedAt, bool isComplete)
        => new(AppleTrades, day, RetrievedAt(retrievedAt), isComplete, Trades(day, count));

    private static HistoryDay<Bar> MinuteBarDay(Timestamp retrievedAt)
    {
        var price = Price.FromDecimal(250m);
        var bar = new Bar(AppleTrades.Instrument, BarPeriod.OneMinute, At(Monday, 14, 30), price, price, price, price, Quantity.FromDecimal(10m));
        return new HistoryDay<Bar>(_appleMinutes, Monday, RetrievedAt(retrievedAt), true, new[] { bar });
    }
}
