namespace Njord.Host.Tests;

public sealed class RunBacktestCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-run-").FullName;
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        _output.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Command_needs_one_file_that_exists()
    {
        Assert.True(RunBacktestCommand.IsAsked(["run-backtest"]));
        Assert.Equal(RunBacktestCommand.Misused, await RunAsync());
        Assert.Equal(RunBacktestCommand.Misused, await RunAsync("one.json", "two.json"));
        Assert.Equal(RunBacktestCommand.Misused, await RunAsync(Path.Combine(_folder, "absent.json")));
        Assert.Contains("does not exist", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refused_backtest_says_why()
    {
        var file = Path.Combine(_folder, "backtest.json");
        await File.WriteAllTextAsync(file, """
            { "agent": "buy-and-hold", "firstDay": "2025-01-01", "lastDay": "2025-01-31", "initialCash": 1000, "currency": "USD", "source": "MASSIVE",
              "instruments": [ { "symbol": "EQ:AAPL.US", "prices": "bars-1d", "commission": {} } ] }
            """, TestContext.Current.CancellationToken);

        Assert.Equal(RunBacktestCommand.NotDone, await RunAsync(file));

        var output = _output.ToString();
        Assert.Contains(": Refused.", output, StringComparison.Ordinal);
        Assert.Contains("EQ:AAPL.US is not in the instrument reference: import it first.", output, StringComparison.Ordinal);
    }

    private Task<int> RunAsync(params string[] arguments)
        => RunBacktestCommand.RunAsync(
            ["run-backtest", .. arguments, $"--Njord:Data:Folder={_folder}"], _output, TestContext.Current.CancellationToken);
}
