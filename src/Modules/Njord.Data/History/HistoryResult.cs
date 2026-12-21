using Njord.Domain.MarketData;

namespace Njord.Data.History;

/// <summary>The days of history asked for, read one by one as they are enumerated; or why they cannot be had.</summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
public sealed class HistoryResult<TEvent>
    where TEvent : struct, IMarketDataEvent
{
    /// <summary>The days are available.</summary>
    public HistoryResult(IAsyncEnumerable<HistoryDay<TEvent>> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        Days = days;
    }

    /// <summary>The days cannot be had.</summary>
    public HistoryResult(HistoryFailure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        Days = AsyncEnumerable.Empty<HistoryDay<TEvent>>();
        Failure = failure;
    }

    /// <summary>True when every day asked for is available.</summary>
    public bool IsSuccess
        => Failure is null;

    /// <summary>
    /// The days, in order, trimmed to the period asked for; read from the cache or the store as they are enumerated.
    /// Empty on failure.
    /// </summary>
    public IAsyncEnumerable<HistoryDay<TEvent>> Days { get; }

    /// <summary>Why the days cannot be had; null on success.</summary>
    public HistoryFailure? Failure { get; }
}
