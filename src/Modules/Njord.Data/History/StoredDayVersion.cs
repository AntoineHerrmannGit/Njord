using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.History;

/// <summary>What the store knows of one version of a day, without reading its events.</summary>
/// <param name="Day">The UTC day.</param>
/// <param name="Provenance">Where the version comes from; its retrieval time is when it became known.</param>
/// <param name="IsComplete">False while the source may still add to the day.</param>
/// <param name="EventCount">Number of events; zero for a day when nothing happened.</param>
public sealed record StoredDayVersion(DateOnly Day, DataProvenance Provenance, bool IsComplete, int EventCount)
{
    /// <summary>When the version became known to Njord: the time it was retrieved.</summary>
    public Timestamp KnownSince
        => Provenance.RetrievedAt;
}
