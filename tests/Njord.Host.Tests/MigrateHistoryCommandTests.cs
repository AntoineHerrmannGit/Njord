using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Host.Tests;

public sealed class MigrateHistoryCommandTests : IDisposable
{
    private static readonly SeriesKey _appleTrades = new(new InstrumentId(1842), MarketDataType.Trades, new DataSource("MASSIVE"));
    private static readonly DateOnly _monday = new(2026, 12, 14);

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-migrate-").FullName;
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        _output.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private string DataFolder
        => Path.Combine(_folder, "data");

    private string TargetFolder
        => Path.Combine(_folder, "target");

    [Fact]
    public void Command_is_asked_by_its_first_argument_only()
    {
        Assert.True(MigrateHistoryCommand.IsAsked(["migrate-history", "--to", "x"]));
        Assert.False(MigrateHistoryCommand.IsAsked([]));
        Assert.False(MigrateHistoryCommand.IsAsked(["--to", "x", "migrate-history"]));
    }

    [Fact]
    public async Task History_of_the_data_folder_is_copied_with_its_versions()
    {
        var source = StoreIn(DataFolder);
        await source.WriteDayAsync(TradesDay(1, At(23)), TestContext.Current.CancellationToken);
        await source.WriteDayAsync(TradesDay(2, At(47)), TestContext.Current.CancellationToken);

        var exitCode = await RunAsync("migrate-history", "--to", TargetFolder, $"--Njord:Data:Folder={DataFolder}");

        Assert.Equal(MigrateHistoryCommand.Succeeded, exitCode);
        var coverage = await StoreIn(TargetFolder).GetCoverageAsync(_appleTrades, TestContext.Current.CancellationToken);
        Assert.Equal(2, coverage.VersionsOf(_monday).Count);
        Assert.Contains("1 series, 2 versions copied, 0 already there, 0 left out.", _output.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, (await StoreIn(DataFolder).GetCoverageAsync(_appleTrades, TestContext.Current.CancellationToken)).VersionsOf(_monday).Count);
    }

    [Fact]
    public async Task Copy_run_again_copies_nothing_more()
    {
        await StoreIn(DataFolder).WriteDayAsync(TradesDay(1, At(23)), TestContext.Current.CancellationToken);
        await RunAsync("migrate-history", "--to", TargetFolder, $"--Njord:Data:Folder={DataFolder}");

        var exitCode = await RunAsync("migrate-history", "--to", TargetFolder, $"--Njord:Data:Folder={DataFolder}");

        Assert.Equal(MigrateHistoryCommand.Succeeded, exitCode);
        Assert.Contains("1 series, 0 versions copied, 1 already there, 0 left out.", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Versions_left_out_make_the_command_fail()
    {
        await StoreIn(DataFolder).WriteDayAsync(TradesDay(1, At(23)), TestContext.Current.CancellationToken);
        await StoreIn(TargetFolder).WriteDayAsync(TradesDay(2, At(47)), TestContext.Current.CancellationToken);

        var exitCode = await RunAsync("migrate-history", "--to", TargetFolder, $"--Njord:Data:Folder={DataFolder}");

        Assert.Equal(MigrateHistoryCommand.LeftOut, exitCode);
        Assert.Contains("1 left out", _output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("migrate-history")]
    [InlineData("migrate-history", "--to")]
    [InlineData("migrate-history", "--to", " ")]
    public async Task Command_without_its_target_says_how_to_use_it(params string[] args)
    {
        var exitCode = await RunAsync(args);

        Assert.Equal(MigrateHistoryCommand.Misused, exitCode);
        Assert.Contains("Usage: Njord.Host migrate-history --to <folder>", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Data_folder_is_not_copied_onto_itself()
    {
        Directory.CreateDirectory(DataFolder);

        var exitCode = await RunAsync("migrate-history", "--to", DataFolder + Path.DirectorySeparatorChar, $"--Njord:Data:Folder={DataFolder}");

        Assert.Equal(MigrateHistoryCommand.Misused, exitCode);
        Assert.Contains("is the data folder itself", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_data_folder_is_reported_and_not_created()
    {
        var exitCode = await RunAsync("migrate-history", "--to", TargetFolder, $"--Njord:Data:Folder={DataFolder}");

        Assert.Equal(MigrateHistoryCommand.Misused, exitCode);
        Assert.False(Directory.Exists(DataFolder));
        Assert.False(Directory.Exists(TargetFolder));
    }

    private Task<int> RunAsync(params string[] args)
        => MigrateHistoryCommand.RunAsync(args, _output, TestContext.Current.CancellationToken);

    private static ParquetMarketDataStore StoreIn(string folder)
        => new(new LocalDiskBackend(folder));

    private static Timestamp At(int hoursAfterMonday)
        => DayRange.StartOf(_monday) + TimeSpanNs.FromSeconds(hoursAfterMonday * 3_600L);

    private static HistoryDay<Trade> TradesDay(int count, Timestamp retrievedAt)
    {
        var trades = new Trade[count];
        for (var index = 0; index < count; index++)
        {
            var time = DayRange.StartOf(_monday) + TimeSpanNs.FromSeconds(3_600L * (index + 10));
            trades[index] = new Trade(_appleTrades.Instrument, time, time, Price.FromDecimal(100m + index), Quantity.FromDecimal(10m));
        }

        var provenance = new DataProvenance(_appleTrades.Source, "stocks/trades", retrievedAt, "0.1.0");
        return new HistoryDay<Trade>(_appleTrades, _monday, provenance, true, trades);
    }
}
