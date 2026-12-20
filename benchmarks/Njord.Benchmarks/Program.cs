using BenchmarkDotNet.Running;
using Njord.Benchmarks.EndToEnd;

namespace Njord.Benchmarks;

/// <summary>
/// Runs the measures of the bus: <c>e2e</c> for the end-to-end measure between processes (<c>e2e --quick</c> for a
/// short run), <c>peer</c> for a process of that measure, anything else for BenchmarkDotNet (<c>--filter *</c>).
/// </summary>
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == EndToEndCommand.Name)
        {
            return await EndToEndCommand.RunAsync(args[1..]);
        }

        if (args.Length > 0 && args[0] == PeerCommand.Name)
        {
            return await PeerCommand.RunAsync(args[1..]);
        }

        var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        var isEveryBenchmarkRun = summaries.All(summary => !summary.HasCriticalValidationErrors && summary.Reports.All(report => report.Success));
        return isEveryBenchmarkRun ? 0 : 1;
    }
}
