using Njord.Domain.Rates;
using Njord.Domain.Time;

namespace Njord.Data.Rates;

/// <summary>The curve of a day as Njord recorded it; a revision by the source is another version, recorded later.</summary>
/// <param name="Day">The day the rates are of.</param>
/// <param name="Curve">The rates.</param>
/// <param name="KnownSince">When Njord recorded this version.</param>
public sealed record RateCurveVersion(DateOnly Day, RateCurve Curve, Timestamp KnownSince);
