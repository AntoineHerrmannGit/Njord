using Njord.Domain.Time;

namespace Njord.Data.History;

/// <summary>
/// What the store knows of one version of a day without reading it: enough to choose the version to read. Its full
/// provenance comes with the day itself (<see cref="HistoryDay{TEvent}.Provenance"/>).
/// </summary>
/// <param name="Day">The UTC day.</param>
/// <param name="KnownSince">When the version became known to Njord: the retrieval time of its provenance.</param>
/// <param name="IsComplete">False while the source may still add to the day.</param>
/// <param name="EventCount">Number of events; zero for a day when nothing happened.</param>
public sealed record StoredDayVersion(DateOnly Day, Timestamp KnownSince, bool IsComplete, int EventCount);
