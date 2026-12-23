namespace Njord.Backtest.Replay;

/// <summary>A replay ready to run, or all the history it lacks.</summary>
public sealed class ReplayPreparationResult
{
    /// <summary>The replay is ready.</summary>
    public ReplayPreparationResult(MarketReplay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        Replay = replay;
        Missing = [];
    }

    /// <summary>The replay cannot run.</summary>
    public ReplayPreparationResult(IReadOnlyList<MissingHistory> missing)
    {
        ArgumentNullException.ThrowIfNull(missing);
        Missing = missing;
    }

    /// <summary>The replay; null when history is missing.</summary>
    public MarketReplay? Replay { get; }

    /// <summary>The history to load first; empty when the replay is ready.</summary>
    public IReadOnlyList<MissingHistory> Missing { get; }
}
