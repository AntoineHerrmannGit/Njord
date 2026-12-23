using Njord.Contracts.Backtests;

namespace Njord.Host.Tests;

/// <summary>
/// The launcher with the programs <c>sort</c> and <c>whoami</c>, on every system, in place of a Worker that never ends
/// before its input is closed, and of one that ends without an answer.
/// </summary>
public sealed class BacktestWorkerLauncherTests
{
    private readonly Guid _id = Guid.NewGuid();

    [Fact]
    public async Task Worker_that_is_absent_or_ends_too_early_is_a_failure()
    {
        var absent = await RunAsync("no-such-worker", CancellationToken.None);
        var crashed = await RunAsync("whoami", CancellationToken.None);

        Assert.Equal((BacktestOutcome.Failed, BacktestOutcome.Failed), (absent.Outcome, crashed.Outcome));
        Assert.Contains("cannot be started", Assert.Single(absent.Problems), StringComparison.Ordinal);
        Assert.Contains("before the end of the backtest", Assert.Single(crashed.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Stopped_worker_has_its_input_closed()
    {
        using var stopping = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        Assert.Equal(BacktestOutcome.Stopped, (await RunAsync("sort", stopping.Token)).Outcome);
    }

    [Fact]
    public async Task Worker_shipped_answers()
    {
        var finished = await RunAsync(new BacktestWorkerOptions().WorkerPathOrDefault(), CancellationToken.None);

        Assert.Equal((_id, BacktestOutcome.Refused), (finished.BacktestId, finished.Outcome));
    }

    [Fact]
    public void Number_of_workers_is_positive()
    {
        Assert.True(new BacktestWorkerOptions().MaximumWorkersOrDefault() >= 1);
        Assert.Throws<InvalidOperationException>(() => new BacktestWorkerOptions { MaximumWorkers = 0 }.MaximumWorkersOrDefault());
    }

    private Task<BacktestFinished> RunAsync(string worker, CancellationToken stopping)
        => new BacktestWorkerLauncher(worker, new Dictionary<string, string?>()).RunAsync(_id, "{}", _ => Task.CompletedTask, stopping);
}
