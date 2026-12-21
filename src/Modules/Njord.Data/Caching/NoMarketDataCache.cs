using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Caching;

/// <summary>No cache: every day is read from the history. The default.</summary>
public sealed class NoMarketDataCache : IMarketDataCache
{
    /// <inheritdoc />
    public ValueTask<HistoryDay<TEvent>?> FindAsync<TEvent>(
        SeriesKey series,
        DateOnly day,
        Timestamp knownSince,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
        => ValueTask.FromResult<HistoryDay<TEvent>?>(null);

    /// <inheritdoc />
    public ValueTask KeepAsync<TEvent>(HistoryDay<TEvent> day, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
        => ValueTask.CompletedTask;
}
