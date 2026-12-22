using System.Collections.Concurrent;
using System.Threading.Channels;
using Njord.Data.Rates;

namespace Njord.Business.Tests.Rates;

/// <summary>Rate curves kept in memory, whose saves a test can wait for.</summary>
internal sealed class AwaitableRateCurveStore : IRateCurveStore
{
    private readonly ConcurrentDictionary<RateCurveId, RateCurveHistory> _histories = [];
    private readonly Channel<RateCurveHistory> _saves = Channel.CreateUnbounded<RateCurveHistory>();

    /// <summary>The histories saved, in order.</summary>
    public ChannelReader<RateCurveHistory> Saves
        => _saves.Reader;

    /// <summary>Puts <paramref name="history"/> in the store, as an earlier run of Njord did.</summary>
    public void Put(RateCurveHistory history)
        => _histories[history.Id] = history;

    public Task<RateCurveHistory> LoadAsync(RateCurveId id, CancellationToken cancellationToken)
        => Task.FromResult(_histories.GetValueOrDefault(id) ?? RateCurveHistory.Empty(id));

    public Task SaveAsync(RateCurveHistory history, CancellationToken cancellationToken)
    {
        Put(history);
        _saves.Writer.TryWrite(history);
        return Task.CompletedTask;
    }
}
