using Njord.Domain.MarketData;

namespace Njord.Data.History;

/// <summary>What the copy of a series from one store to another did.</summary>
/// <param name="Series">The series.</param>
/// <param name="CopiedVersions">Versions of days written to the target.</param>
/// <param name="PresentVersions">Versions the target already held, e.g. copied by an earlier run.</param>
/// <param name="ConflictingVersions">
/// Versions left out because the target holds a newer version of their day that the source lacks: the target was
/// written by something else since, and is left as it is.
/// </param>
public sealed record MigratedSeries(SeriesKey Series, int CopiedVersions, int PresentVersions, int ConflictingVersions);
