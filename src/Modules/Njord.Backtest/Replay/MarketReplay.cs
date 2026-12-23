using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>
/// Replays market data and sessions in the order they became known (architecture §5.1): merges the series, moves the
/// clock to each event, then gives it to the handler. Nothing the handler receives was unknown at the time of the
/// clock. Runs once; <see cref="ReplayPreparation"/> prepares it.
/// </summary>
public sealed class MarketReplay
{
    private readonly IReadOnlyList<ReplaySource> _sources;
    private readonly ReplayClock _clock;
    private bool _hasRun;

    /// <summary>Creates a replay of <paramref name="sources"/>.</summary>
    internal MarketReplay(IReadOnlyList<ReplaySource> sources, Timestamp from)
    {
        _sources = sources;
        _clock = new ReplayClock(from);
    }

    /// <summary>The simulated time: the start of the period, then the instant of the event being handled.</summary>
    public IClock Clock
        => _clock;

    /// <summary>
    /// Gives every event to <paramref name="handler"/>, one at a time, until the last one. The loop only waits when the
    /// next day of a series is not read yet. An exception of the handler or of the history stops the replay.
    /// </summary>
    /// <exception cref="InvalidOperationException">The replay already ran.</exception>
    public async Task RunAsync(IReplayHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (_hasRun)
        {
            throw new InvalidOperationException("A replay runs only once: prepare another one.");
        }

        _hasRun = true;
        try
        {
            foreach (var source in _sources)
            {
                source.Start(cancellationToken);
            }

            await ReplayAsync(handler, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            foreach (var source in _sources)
            {
                await source.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task ReplayAsync(IReplayHandler handler, CancellationToken cancellationToken)
    {
        // Each source is in the queue once, at the place of its current event.
        var queue = new PriorityQueue<ReplaySource, ReplayOrder>(_sources.Count);
        foreach (var source in _sources)
        {
            if (await source.LoadNextAsync().ConfigureAwait(false))
            {
                queue.Enqueue(source, source.Order);
            }
        }

        while (queue.TryPeek(out var next, out var order))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_clock.TryAdvanceTo(order.KnownAt))
            {
                throw new InvalidOperationException($"An event known at {order.KnownAt} came after {_clock.Now}.");
            }

            next.Deliver(handler);
            if (next.TryMoveNext() || await next.LoadNextAsync().ConfigureAwait(false))
            {
                queue.DequeueEnqueue(next, next.Order);
            }
            else
            {
                queue.Dequeue();
            }
        }
    }
}
