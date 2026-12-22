namespace Njord.Data.Rates;

/// <summary>What an update of a rate curve did.</summary>
/// <param name="Curve">The curve.</param>
/// <param name="AddedCount">The days added.</param>
/// <param name="RevisedCount">The days already recorded whose figures changed at the source.</param>
/// <param name="LastDay">The last day now recorded; null when there is none.</param>
/// <param name="Failure">Why the source gave nothing, for the user; null on success. The days recorded are then untouched.</param>
public sealed record RateCurveUpdateReport(RateCurveId Curve, int AddedCount, int RevisedCount, DateOnly? LastDay, string? Failure);
