using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.History;

/// <summary>
/// A history kept in memory, lost with the process: for generated data, short sessions and tests. Safe to use from
/// several threads.
/// </summary>
public sealed class InMemoryMarketDataStore : IMarketDataStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<SeriesKey, Dictionary<DateOnly, List<InMemoryDayVersion>>> _versionsBySeries = [];

    /// <inheritdoc />
    public Task<IReadOnlyList<SeriesKey>> ListSeriesAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IReadOnlyList<SeriesKey> series = _versionsBySeries.Keys.ToList();
            return Task.FromResult(series);
        }
    }

    /// <inheritdoc />
    public Task<SeriesCoverage> GetCoverageAsync(SeriesKey series, CancellationToken cancellationToken)
    {
        var versions = new List<StoredDayVersion>();
        lock (_gate)
        {
            if (_versionsBySeries.TryGetValue(series, out var days))
            {
                foreach (var dayVersions in days.Values)
                {
                    versions.AddRange(dayVersions.Select(version => version.Description));
                }
            }
        }

        return Task.FromResult(new SeriesCoverage(series, versions));
    }

    /// <inheritdoc />
    public Task WriteDayAsync<TEvent>(HistoryDay<TEvent> day, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        ArgumentNullException.ThrowIfNull(day);
        lock (_gate)
        {
            if (!_versionsBySeries.TryGetValue(day.Series, out var days))
            {
                days = [];
                _versionsBySeries.Add(day.Series, days);
            }

            if (!days.TryGetValue(day.Day, out var versions))
            {
                versions = [];
                days.Add(day.Day, versions);
            }

            AddVersion(versions, day);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<HistoryDay<TEvent>?> ReadDayAsync<TEvent>(
        SeriesKey series,
        DateOnly day,
        Timestamp asOf,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        HistoryDay<TEvent>? found = null;
        lock (_gate)
        {
            if (_versionsBySeries.TryGetValue(series, out var days) && days.TryGetValue(day, out var versions))
            {
                foreach (var version in versions)
                {
                    if (version.Description.KnownSince <= asOf)
                    {
                        found = (HistoryDay<TEvent>)version.Day;
                    }
                }
            }
        }

        return Task.FromResult(found);
    }

    private static void AddVersion<TEvent>(List<InMemoryDayVersion> versions, HistoryDay<TEvent> day)
        where TEvent : struct, IMarketDataEvent
    {
        var description = new StoredDayVersion(day.Day, day.Provenance.RetrievedAt, day.IsComplete, day.Events.Length);
        var entry = new InMemoryDayVersion(description, day);
        if (versions.Count == 0)
        {
            versions.Add(entry);
            return;
        }

        var latest = versions[^1].Description;
        if (description.KnownSince <= latest.KnownSince)
        {
            throw new ArgumentException(
                $"{day.Series} on {day.Day} retrieved at {day.Provenance.RetrievedAt} is not newer than the version stored.",
                nameof(day));
        }

        if (!latest.IsComplete)
        {
            versions[^1] = entry;
            return;
        }

        if (!day.IsComplete)
        {
            throw new ArgumentException($"{day.Series} on {day.Day} is complete; an incomplete version cannot follow.", nameof(day));
        }

        versions.Add(entry);
    }
}
