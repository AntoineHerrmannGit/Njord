using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>Events known before the replay starts, each at a given instant: corporate actions, expiries.</summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
internal sealed class ScheduledReplaySource<TEvent> : ReplaySource
{
    private readonly List<TEvent> _events;
    private readonly ReplayRank _rank;
    private readonly Func<TEvent, Timestamp> _timeOf;
    private readonly Action<TEvent, IReplayHandler> _deliver;
    private int _index = -1;

    /// <summary>Creates the source; events of the same instant keep the order given.</summary>
    public ScheduledReplaySource(
        IEnumerable<TEvent> events, ReplayRank rank, Func<TEvent, Timestamp> timeOf, Action<TEvent, IReplayHandler> deliver)
    {
        _events = events.OrderBy(timeOf).ToList();
        _rank = rank;
        _timeOf = timeOf;
        _deliver = deliver;
    }

    /// <inheritdoc />
    public override ReplayOrder Order
        => new(_timeOf(_events[_index]), _rank, 0);

    /// <inheritdoc />
    public override void Start(CancellationToken cancellationToken)
    {
        // The events are already in memory.
    }

    /// <inheritdoc />
    public override bool TryMoveNext()
    {
        if (_index + 1 >= _events.Count)
        {
            return false;
        }

        _index++;
        return true;
    }

    /// <inheritdoc />
    public override ValueTask<bool> LoadNextAsync()
    {
        var isFirstCall = _index < 0;
        return ValueTask.FromResult(isFirstCall && TryMoveNext());
    }

    /// <inheritdoc />
    public override void Deliver(IReplayHandler handler)
        => _deliver(_events[_index], handler);

    /// <inheritdoc />
    public override ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
