namespace Njord.Host;

/// <summary>Settings of the backtest processes, section <c>Njord:Backtest</c> of the configuration.</summary>
internal sealed class BacktestWorkerOptions
{
    /// <summary>Path of the Worker; empty for the one shipped in <c>worker/</c> beside the Host.</summary>
    public string? WorkerPath { get; set; }

    /// <summary>Most backtests running at once, the others waiting for their turn; empty for one per two processors.</summary>
    public int? MaximumWorkers { get; set; }

    /// <summary>The path of the Worker, the default filled in.</summary>
    public string WorkerPathOrDefault()
    {
        if (!string.IsNullOrWhiteSpace(WorkerPath))
        {
            return WorkerPath;
        }

        var file = OperatingSystem.IsWindows() ? "Njord.Worker.exe" : "Njord.Worker";
        return Path.Combine(AppContext.BaseDirectory, "worker", file);
    }

    /// <summary>The number of Workers, the default filled in: a backtest also reads its files ahead on another thread.</summary>
    /// <exception cref="InvalidOperationException">The setting is not positive.</exception>
    public int MaximumWorkersOrDefault()
    {
        if (MaximumWorkers is null)
        {
            return Math.Max(1, Environment.ProcessorCount / 2);
        }

        if (MaximumWorkers < 1)
        {
            throw new InvalidOperationException($"Njord:Backtest:MaximumWorkers must be at least 1, not {MaximumWorkers}.");
        }

        return MaximumWorkers.Value;
    }
}
