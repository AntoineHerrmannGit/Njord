using Njord.Backtest.Results;

namespace Njord.Backtest.Tests.Requests;

/// <summary>Keeps the runs in memory.</summary>
internal sealed class MemoryRunStore : IBacktestRunStore
{
    public Dictionary<string, (BacktestManifest Manifest, BacktestResult Result)> Runs { get; } = [];

    public bool Contains(string id)
        => Runs.ContainsKey(id);

    public Task SaveAsync(BacktestManifest manifest, BacktestResult result, CancellationToken cancellationToken)
    {
        Runs.Add(manifest.Id, (manifest, result));
        return Task.CompletedTask;
    }
}
