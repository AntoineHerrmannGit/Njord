using System.Text.Json;
using Njord.Contracts.Backtests;

namespace Njord.Worker.Tests;

public sealed class BacktestWorkerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-worker-").FullName;
    private readonly StringWriter _output = new();
    private readonly StringWriter _errors = new();

    public void Dispose()
    {
        _output.Dispose();
        _errors.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("run-backtest file.json")]
    public async Task Worker_started_by_hand_says_how_to_run_a_backtest(string input)
    {
        using var reader = new StringReader(input);

        Assert.Equal(BacktestWorker.Misused, await BacktestWorker.RunAsync(reader, _output, _errors));

        Assert.Contains("Njord.Host run-backtest", _errors.ToString(), StringComparison.Ordinal);
        Assert.Empty(_output.ToString());
    }

    [Fact]
    public async Task Wrong_request_is_told_on_the_output()
    {
        using var input = new OpenReader(Job("{}"));

        var finished = await RunAsync(input);

        Assert.Equal(BacktestOutcome.Refused, finished.Outcome);
        Assert.Contains("agent", Assert.Single(finished.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Worker_stops_when_its_input_is_closed()
    {
        // The input ends just after the job: the Host is gone.
        using var input = new StringReader(Job("""
            { "agent": "buy-and-hold", "firstDay": "2025-01-01", "lastDay": "2025-01-31", "initialCash": 1, "currency": "USD", "source": "TEST",
              "instruments": [ { "symbol": "EQ:AAPL.US", "prices": "bars-1d", "commission": {} } ] }
            """));

        Assert.Equal(BacktestOutcome.Stopped, (await RunAsync(input)).Outcome);
    }

    private string Job(string request)
        => JsonSerializer.Serialize(new BacktestJob(Guid.NewGuid(), request, new Dictionary<string, string?> { ["Njord:Data:Folder"] = _folder }));

    private async Task<BacktestFinished> RunAsync(TextReader input)
    {
        Assert.Equal(BacktestWorker.Succeeded, await BacktestWorker.RunAsync(input, _output, _errors));
        var line = Assert.Single(_output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries));
        return JsonSerializer.Deserialize<BacktestWorkerOutput>(line)!.Finished!;
    }
}
