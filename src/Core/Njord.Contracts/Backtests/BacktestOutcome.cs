namespace Njord.Contracts.Backtests;

/// <summary>How a backtest ended.</summary>
public enum BacktestOutcome
{
    /// <summary>It ran to the end, and its results are kept.</summary>
    Succeeded = 1,

    /// <summary>The request is wrong; nothing ran.</summary>
    Refused = 2,

    /// <summary>Some history is not in the data folder; nothing ran.</summary>
    HistoryMissing = 3,

    /// <summary>It was stopped, by a user or with the Host; nothing is kept.</summary>
    Stopped = 4,

    /// <summary>The agent or the process failed; nothing is kept.</summary>
    Failed = 5,
}
