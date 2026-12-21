namespace Njord.Data.History;

/// <summary>The outcome of fetching complete days again to record the corrections of their source.</summary>
/// <param name="CorrectedDays">Days whose data changed, stored as a new version.</param>
/// <param name="UnchangedDays">Days fetched again with the same data, left as they were.</param>
/// <param name="Failure">Why some days could not be fetched; null when all were.</param>
public sealed record RefreshResult(int CorrectedDays, int UnchangedDays, HistoryFailure? Failure)
{
    /// <summary>True when every day was fetched again.</summary>
    public bool IsSuccess
        => Failure is null;
}
