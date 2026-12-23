namespace Njord.Backtest.Replay;

/// <summary>Why a day of history cannot be replayed.</summary>
public enum MissingHistoryReason
{
    /// <summary>The day was not in the local history at the date of knowledge.</summary>
    NotLoaded = 1,

    /// <summary>
    /// The day was loaded before its source had finished it. It will be replaced, so a replay of it could not be run
    /// again.
    /// </summary>
    Incomplete = 2,
}
