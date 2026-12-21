using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Caching;

/// <summary>
/// An optional cache of days already read from the history, to avoid reading and decoding them again: in memory, or a
/// shared service. Only complete days are cached, by version, so an entry never goes stale. Reading works the same
/// without it.
/// </summary>
public interface IMarketDataCache
{
    /// <summary>
    /// The version of <paramref name="day"/> known since <paramref name="knownSince"/>, or null when it is not cached.
    /// </summary>
    ValueTask<HistoryDay<TEvent>?> FindAsync<TEvent>(
        SeriesKey series,
        DateOnly day,
        Timestamp knownSince,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent;

    /// <summary>Keeps a complete day, if the cache has room for it.</summary>
    ValueTask KeepAsync<TEvent>(HistoryDay<TEvent> day, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent;
}
