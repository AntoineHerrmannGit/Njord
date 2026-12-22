using Njord.Domain.Rates;

namespace Njord.Data.Rates;

/// <summary>A curve as a source publishes it.</summary>
/// <param name="Day">The day the rates are of, not that of the publication, which is often the next one.</param>
/// <param name="Curve">The rates.</param>
public sealed record PublishedRateCurve(DateOnly Day, RateCurve Curve);
