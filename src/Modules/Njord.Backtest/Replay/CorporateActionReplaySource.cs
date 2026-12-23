using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>The corporate actions that take effect during a replay.</summary>
internal sealed class CorporateActionReplaySource : ReplaySource
{
    private readonly List<ScheduledCorporateAction> _actions;
    private int _index = -1;

    /// <summary>Creates the source.</summary>
    public CorporateActionReplaySource(IReadOnlyList<ScheduledCorporateAction> actions, Timestamp from, Timestamp until)
        => _actions = actions
            .Where(action => action.EffectiveAt >= from && action.EffectiveAt < until)
            .OrderBy(action => action.EffectiveAt)
            .ToList();

    /// <inheritdoc />
    public override ReplayOrder Order
        => new(_actions[_index].EffectiveAt, ReplayRank.CorporateAction, 0);

    /// <inheritdoc />
    public override void Start(CancellationToken cancellationToken)
    {
        // The actions are already in memory.
    }

    /// <inheritdoc />
    public override bool TryMoveNext()
    {
        if (_index + 1 >= _actions.Count)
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
        => handler.OnCorporateAction(_actions[_index].Action);

    /// <inheritdoc />
    public override ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
