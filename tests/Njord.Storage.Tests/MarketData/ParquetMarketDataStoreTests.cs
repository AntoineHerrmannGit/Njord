using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Storage.Tests.MarketData;

public sealed class ParquetMarketDataStoreTests : IDisposable
{
    private static readonly Timestamp _evening = At(Monday, 23, 0);

    private readonly TemporaryFolder _folder = new();
    private readonly LocalDiskBackend _backend;
    private readonly ParquetMarketDataStore _store;

    public ParquetMarketDataStoreTests()
    {
        _backend = new LocalDiskBackend(_folder.Path);
        _store = new ParquetMarketDataStore(_backend);
    }

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public async Task Day_file_is_named_after_what_it_holds_in_the_folder_of_its_series()
    {
        await _store.WriteDayAsync(Day(Trades(Monday, 3), _evening, isComplete: true), TestContext.Current.CancellationToken);

        Assert.Equal(
            ["2026-12-14.v20261214T230000000000000Z.complete.3.parquet"],
            _backend.ListFiles("marketdata/trades/POLYGON/1842/2026"));
    }

    [Fact]
    public async Task Another_process_sees_what_was_written()
    {
        await _store.WriteDayAsync(Day(Trades(Monday, 3), _evening, isComplete: true), TestContext.Current.CancellationToken);

        var otherProcess = new ParquetMarketDataStore(new LocalDiskBackend(_folder.Path));

        var coverage = await otherProcess.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        var read = await otherProcess.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.Equal(3, coverage.Latest(Monday)!.EventCount);
        Assert.Equal(Trades(Monday, 3), read!.Events.ToArray());
        Assert.Equal(RetrievedAt(_evening), read.Provenance);
    }

    [Fact]
    public async Task File_left_half_written_by_a_crash_is_ignored()
    {
        var folder = Path.Combine(_folder.Path, "marketdata", "trades", "POLYGON", "1842", "2026");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(
            Path.Combine(folder, $"2026-12-14.v20261214T230000000000000Z.complete.3.parquet.0123{LocalDiskBackend.TemporarySuffix}"),
            "half",
            TestContext.Current.CancellationToken);

        var coverage = await _store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);

        Assert.Empty(coverage.Days);
    }

    [Fact]
    public void Write_that_fails_leaves_no_file()
    {
        Assert.Throws<InvalidOperationException>(
            () => _backend.CreateAtomically("marketdata/x/file.parquet", _ => throw new InvalidOperationException("Disk full.")));

        Assert.Empty(Directory.EnumerateFiles(_folder.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Replaced_incomplete_version_left_by_a_crash_does_not_count()
    {
        await _store.WriteDayAsync(Day(Trades(Monday, 1), At(Monday, 15, 0), isComplete: false), TestContext.Current.CancellationToken);
        var folder = Path.Combine(_folder.Path, "marketdata", "trades", "POLYGON", "1842", "2026");
        var firstVersion = Directory.GetFiles(folder).Single();
        var copy = $"{firstVersion}.copy";
        File.Copy(firstVersion, copy);
        await _store.WriteDayAsync(Day(Trades(Monday, 2), At(Monday, 16, 0), isComplete: false), TestContext.Current.CancellationToken);

        File.Move(copy, firstVersion);

        var coverage = await _store.GetCoverageAsync(AppleTrades, TestContext.Current.CancellationToken);
        var version = Assert.Single(coverage.VersionsOf(Monday));
        Assert.Equal(2, version.EventCount);
        var read = await _store.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.Equal(2, read!.Events.Length);
    }

    [Fact]
    public async Task Incomplete_version_being_read_can_be_replaced()
    {
        await _store.WriteDayAsync(Day(Trades(Monday, 1), At(Monday, 15, 0), isComplete: false), TestContext.Current.CancellationToken);
        var oldFile = _backend.ListFiles("marketdata/trades/POLYGON/1842/2026").Single();
        using var reader = _backend.OpenRead($"marketdata/trades/POLYGON/1842/2026/{oldFile}");

        await _store.WriteDayAsync(Day(Trades(Monday, 2), At(Monday, 16, 0), isComplete: false), TestContext.Current.CancellationToken);

        Assert.True(reader.CanRead);
        var files = _backend.ListFiles("marketdata/trades/POLYGON/1842/2026");
        Assert.DoesNotContain(oldFile, files);
    }

    [Fact]
    public async Task Large_day_spans_several_row_groups()
    {
        var open = At(Monday, 14, 30);
        var trades = Enumerable.Range(0, 300_000)
            .Select(index => new Trade(
                AppleTrades.Instrument,
                open + TimeSpanNs.FromMilliseconds(index),
                open + TimeSpanNs.FromMilliseconds(index) + new TimeSpanNs(index),
                Price.FromDecimal(100m + (index % 500 * 0.01m)),
                Quantity.FromDecimal(index % 7 * 100m)))
            .ToArray();

        await _store.WriteDayAsync(Day(trades, _evening, isComplete: true), TestContext.Current.CancellationToken);

        var read = await _store.ReadDayAsync<Trade>(AppleTrades, Monday, Timestamp.MaxValue, TestContext.Current.CancellationToken);
        Assert.Equal(trades, read!.Events.ToArray());
    }

    private static HistoryDay<Trade> Day(Trade[] trades, Timestamp retrievedAt, bool isComplete)
        => new(AppleTrades, Monday, RetrievedAt(retrievedAt), isComplete, trades);

    [Fact]
    public async Task Folders_that_name_no_series_are_not_listed()
    {
        await _store.WriteDayAsync(Day(Trades(Monday, 1), _evening, isComplete: true), TestContext.Current.CancellationToken);
        Directory.CreateDirectory(Path.Combine(_folder.Path, "marketdata", "notes", "POLYGON", "1842", "2026"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "marketdata", "trades", "polygon", "1842", "2026"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "marketdata", "trades", "POLYGON", "apple", "2026"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "marketdata", "trades", "POLYGON", "0042", "2026"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "marketdata", "trades", "POLYGON", "7", "2026"));

        var listed = await _store.ListSeriesAsync(TestContext.Current.CancellationToken);

        Assert.Equal([AppleTrades], listed);
    }
}
