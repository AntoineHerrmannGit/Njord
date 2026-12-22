namespace Njord.Reference.CorporateActions;

/// <summary>What an update of corporate actions did.</summary>
/// <param name="WasUpToDate">True when the source was asked recently enough, so that nothing was asked.</param>
/// <param name="AddedCount">Actions that were missing.</param>
/// <param name="CorrectedCount">Actions already known, whose terms changed.</param>
/// <param name="WithdrawnCount">Announced actions the source no longer lists.</param>
/// <param name="Warnings">Actions left out, for the user.</param>
/// <param name="Failure">Why nothing was updated, for the user; null when the source answered or did not need to.</param>
public sealed record CorporateActionUpdateReport(
    bool WasUpToDate,
    int AddedCount,
    int CorrectedCount,
    int WithdrawnCount,
    IReadOnlyList<string> Warnings,
    string? Failure)
{
    /// <summary>Nothing was asked: the source answered recently enough.</summary>
    public static CorporateActionUpdateReport UpToDate { get; } = new(true, 0, 0, 0, [], null);

    /// <summary>Nothing was updated, for <paramref name="reason"/>.</summary>
    public static CorporateActionUpdateReport Failed(string reason)
        => new(false, 0, 0, 0, [], reason);
}
