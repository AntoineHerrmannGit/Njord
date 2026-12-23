using Njord.Backtest.Running;

namespace Njord.Backtest.Tests.Running;

/// <summary>Keeps every progress told, on the thread that tells it.</summary>
internal sealed class RecordingProgress : IProgress<BacktestProgress>
{
    public List<BacktestProgress> Reached { get; } = [];

    public void Report(BacktestProgress value)
        => Reached.Add(value);
}
