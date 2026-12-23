using System.Globalization;
using Njord.Contracts.Backtests;

namespace Njord.Host;

/// <summary>
/// <c>Njord.Host run-backtest &lt;file&gt;</c>: runs the backtest described in a JSON file (docs/06-backtest.md) in a
/// Worker, tells its main results and where the others are, then stops; the Host itself does not start.
/// </summary>
internal static class RunBacktestCommand
{
    public const string Name = "run-backtest";

    public const int Succeeded = 0;
    public const int NotDone = 1;
    public const int Misused = 2;

    /// <summary>True when <paramref name="args"/> ask for this command rather than for the Host.</summary>
    public static bool IsAsked(string[] args)
        => args.Length > 0 && args[0] == Name;

    /// <summary>Runs the command; the arguments starting with <c>--</c> configure the Host as usual, e.g. <c>--Njord:Data:Folder=…</c>.</summary>
    /// <returns><see cref="Succeeded"/>, <see cref="NotDone"/> when the backtest gave no result, or <see cref="Misused"/>.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        var files = args.Skip(1).Where(argument => !argument.StartsWith("--", StringComparison.Ordinal)).ToList();
        if (files.Count != 1)
        {
            await output.WriteLineAsync($"Usage: Njord.Host {Name} <file>").ConfigureAwait(false);
            return Misused;
        }

        if (!File.Exists(files[0]))
        {
            await output.WriteLineAsync($"The file '{files[0]}' does not exist.").ConfigureAwait(false);
            return Misused;
        }

        var request = await File.ReadAllTextAsync(files[0], cancellationToken).ConfigureAwait(false);
        using var host = HostComposition.CreateBuilder(args.Skip(1).Where(argument => argument != files[0]).ToArray()).Build();
        var (folder, _) = HostComposition.DataOf(host);
        var id = Guid.NewGuid();
        var finished = await HostComposition.BacktestsOf(host)
            .RunAsync(id, request, progressed => output.WriteLineAsync(Describe(progressed)), cancellationToken)
            .ConfigureAwait(false);
        foreach (var line in Describe(finished, Path.Combine(folder, "runs", id.ToString("N"))))
        {
            await output.WriteLineAsync(line).ConfigureAwait(false);
        }

        return finished.Outcome == BacktestOutcome.Succeeded ? Succeeded : NotDone;
    }

    private static string Describe(BacktestProgressed progressed)
        => string.Create(CultureInfo.InvariantCulture, $"{progressed.Fraction * 100d,3:0} %  {progressed.Day:yyyy-MM-dd}");

    private static IEnumerable<string> Describe(BacktestFinished finished, string folder)
    {
        yield return $"Backtest {finished.BacktestId:N}: {finished.Outcome}.";
        foreach (var problem in finished.Problems)
        {
            yield return $"  {problem}";
        }

        foreach (var missing in finished.Missing)
        {
            var state = missing.IsIncomplete ? "not final yet" : "not loaded";
            yield return $"  {missing.Symbol} {missing.DataType} from {missing.Source}, {missing.FirstDay:yyyy-MM-dd} to {missing.LastDay:yyyy-MM-dd}: {state}";
        }

        if (finished.Summary is null)
        {
            yield break;
        }

        var summary = finished.Summary;
        yield return string.Create(CultureInfo.InvariantCulture, $"  Final value       {summary.FinalEquity:0.00}");
        yield return string.Create(CultureInfo.InvariantCulture, $"  Profit            {summary.Profit:0.00}");
        yield return $"  Return            {Percent(summary.TotalReturn)}";
        yield return $"  Sharpe ratio      {summary.SharpeRatio?.ToString("0.00", CultureInfo.InvariantCulture) ?? "-"}";
        yield return $"  Maximum drawdown  {Percent(summary.MaximumDrawdown)}";
        yield return $"  Closed trades     {summary.ClosedTrades}";
        if (summary.IncompleteDays > 0)
        {
            yield return $"  Warning: {summary.IncompleteDays} days lack a price or an exchange rate, these figures are not reliable.";
        }

        yield return $"  Results in {folder}";
    }

    private static string Percent(double? fraction)
        => fraction is null ? "-" : string.Create(CultureInfo.InvariantCulture, $"{fraction.Value * 100d:0.00} %");
}
