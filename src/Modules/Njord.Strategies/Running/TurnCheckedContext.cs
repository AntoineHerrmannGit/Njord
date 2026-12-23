using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Strategies.Running;

/// <summary>The context given to a strategy: that of its session, whose actions are refused outside its turn.</summary>
internal sealed class TurnCheckedContext(IStrategyContext session, StrategyTurn turn) : IStrategyContext
{
    #region Reading

    /// <inheritdoc />
    public IClock Clock
        => session.Clock;

    /// <inheritdoc />
    public IReadOnlyList<StrategyInstrument> Instruments
        => session.Instruments;

    /// <inheritdoc />
    public IStrategyPortfolio Portfolio
        => session.Portfolio;

    /// <inheritdoc />
    public IStrategyLog Log
        => session.Log;

    /// <inheritdoc />
    public bool IsMarketOpen(InstrumentId instrument)
        => session.IsMarketOpen(instrument);

    /// <inheritdoc />
    public Order OrderOf(OrderId id)
        => session.OrderOf(id);

    /// <inheritdoc />
    public IReadOnlyList<OrderId> OpenOrdersOn(InstrumentId instrument)
        => session.OpenOrdersOn(instrument);

    #endregion

    #region Trading

    /// <inheritdoc />
    public OrderId Submit(in OrderRequest request)
    {
        turn.Check();
        return session.Submit(in request);
    }

    /// <inheritdoc />
    public OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment)
    {
        turn.Check();
        return session.Amend(id, in amendment);
    }

    /// <inheritdoc />
    public OrderRejectionReason Cancel(OrderId id)
    {
        turn.Check();
        return session.Cancel(id);
    }

    /// <inheritdoc />
    public ExerciseRejection Exercise(InstrumentId contract, Quantity quantity)
    {
        turn.Check();
        return session.Exercise(contract, quantity);
    }

    /// <inheritdoc />
    public void Roll(RollSchedule schedule, DateOnly day)
    {
        turn.Check();
        session.Roll(schedule, day);
    }

    #endregion
}
