using System.Text.Json;
using Njord.Backtest.Replay;
using Njord.Backtest.Requests;
using Njord.Contracts.Backtests;

namespace Njord.Worker;

/// <summary>Runs the backtest read from an input, and tells its progress and its end on an output (<see cref="BacktestJob"/>).</summary>
internal static class BacktestWorker
{
    public const int Succeeded = 0;
    public const int Misused = 2;

    private static readonly TimeSpan _progressInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Runs one job; the outcome is on the output, whatever it is.</summary>
    /// <returns><see cref="Succeeded"/> once the outcome is told, or <see cref="Misused"/> when there is no job.</returns>
    public static async Task<int> RunAsync(TextReader input, TextWriter output, TextWriter errors)
    {
        var line = await input.ReadLineAsync(CancellationToken.None).ConfigureAwait(false);
        var job = line is null ? null : TryReadJob(line);
        if (job is null)
        {
            await errors.WriteLineAsync("Njord.Worker is started by the Host: use Njord.Host run-backtest <file>.").ConfigureAwait(false);
            return Misused;
        }

        using var stopping = new CancellationTokenSource();
        _ = StopOnceClosedAsync(input, stopping);
        var finished = await RunJobAsync(job, output, stopping.Token).ConfigureAwait(false);
        Write(output, new BacktestWorkerOutput(null, finished));
        return Succeeded;
    }

    private static BacktestJob? TryReadJob(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<BacktestJob>(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Waits for the end of the input: the Host asks to stop, or is gone.</summary>
    private static async Task StopOnceClosedAsync(TextReader input, CancellationTokenSource stopping)
    {
        while (await input.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is not null)
        {
            // Nothing else is expected on the input.
        }

        try
        {
            await stopping.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The backtest ended meanwhile.
        }
    }

    private static async Task<BacktestFinished> RunJobAsync(BacktestJob job, TextWriter output, CancellationToken stopping)
    {
        try
        {
            using var worker = WorkerComposition.Build(job.Configuration);
            var progress = new ThrottledProgress(
                reached => Write(output, new BacktestWorkerOutput(new BacktestProgressed(job.BacktestId, reached.Day, reached.Fraction), null)),
                _progressInterval,
                TimeProvider.System);
            var report = await WorkerComposition.RunnerOf(worker)
                .RunAsync(job.BacktestId.ToString("N"), job.Request, progress, stopping)
                .ConfigureAwait(false);
            return Describe(job.BacktestId, report);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            return new BacktestFinished(job.BacktestId, BacktestOutcome.Stopped, ["The backtest was stopped."], [], null);
        }
        catch (Exception exception)
        {
            // Whatever the agent, the disk or the configuration throws ends this backtest only, and is told to the user.
            return new BacktestFinished(job.BacktestId, BacktestOutcome.Failed, [$"{exception.GetType().Name}: {exception.Message}"], [], null);
        }
    }

    private static BacktestFinished Describe(Guid id, BacktestReport report)
    {
        if (report.Problems.Count > 0)
        {
            return new BacktestFinished(id, BacktestOutcome.Refused, report.Problems, [], null);
        }

        if (report.Result is null)
        {
            var missing = report.Missing.Select(Describe).ToList();
            return new BacktestFinished(id, BacktestOutcome.HistoryMissing, ["Some history must be loaded first."], missing, null);
        }

        var statistics = report.Result.Statistics;
        var summary = new BacktestSummary(
            statistics.FinalEquity,
            statistics.Profit,
            statistics.TotalReturn,
            statistics.SharpeRatio,
            statistics.MaxDrawdown?.Depth,
            report.Result.RoundTrips.Count,
            statistics.IncompleteDays);
        return new BacktestFinished(id, BacktestOutcome.Succeeded, [], [], summary);
    }

    private static MissingBacktestHistory Describe(MissingSymbolHistory missing)
    {
        var history = missing.History;
        return new MissingBacktestHistory(
            missing.Symbol.Text,
            missing.SymbolDay,
            history.Series.Type.ToString(),
            history.Series.Source.Name,
            history.Days.First,
            history.Days.Last,
            history.Reason == MissingHistoryReason.Incomplete);
    }

    private static void Write(TextWriter output, BacktestWorkerOutput line)
    {
        output.WriteLine(JsonSerializer.Serialize(line));
        output.Flush();
    }
}
