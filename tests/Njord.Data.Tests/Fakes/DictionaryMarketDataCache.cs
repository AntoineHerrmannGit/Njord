using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Tests.Fakes;

/// <summary>A cache without bound, keyed by series, day and version, that counts its hits.</summary>
internal sealed class DictionaryMarketDataCache : IMarketDataCache
{
    private readonly Dictionary<(SeriesKey Series, DateOnly Day, Timestamp KnownSince), object> _days = [];

    public int Hits { get; private set; }

    public int Kept
        => _days.Count;

    public ValueTask<HistoryDay<TEvent>?> FindAsync<TEvent>(
        SeriesKey series,
        DateOnly day,
        Timestamp knownSince,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        if (!_days.TryGetValue((series, day, knownSince), out var found))
        {
            return ValueTask.FromResult<HistoryDay<TEvent>?>(null);
        }

        Hits++;
        return ValueTask.FromResult<HistoryDay<TEvent>?>((HistoryDay<TEvent>)found);
    }

    public ValueTask KeepAsync<TEvent>(HistoryDay<TEvent> day, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        if (!day.IsComplete)
        {
            throw new InvalidOperationException("Only complete days are kept.");
        }

        _days[(day.Series, day.Day, day.Provenance.RetrievedAt)] = day;
        return ValueTask.CompletedTask;
    }
}
