using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Strategies;

/// <summary>
/// Everything a strategy can reach of the outside world. A backtest, paper trading and live trading each give their own,
/// and the strategy cannot tell them apart (STRAT-02).
/// </summary>
public interface IStrategyContext
{
    /// <summary>The time: simulated in a backtest. The only clock a strategy may read.</summary>
    IClock Clock { get; }

    /// <summary>The instruments of the session, in the order they were asked for.</summary>
    IReadOnlyList<StrategyInstrument> Instruments { get; }

    /// <summary>The positions and the cash.</summary>
    IStrategyPortfolio Portfolio { get; }

    /// <summary>What the strategy writes for its user.</summary>
    IStrategyLog Log { get; }

    /// <summary>True when an order on <paramref name="instrument"/> could be filled now: not expired, and in session.</summary>
    bool IsMarketOpen(InstrumentId instrument);

    /// <summary>Submits an order. When its terms are wrong it is rejected at once, and the strategy is told.</summary>
    OrderId Submit(in OrderRequest request);

    /// <summary>Changes an open order.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why the order is unchanged.</returns>
    OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment);

    /// <summary>Cancels an open order.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why there is nothing to cancel.</returns>
    OrderRejectionReason Cancel(OrderId id);

    /// <summary>The current state of an order of the strategy.</summary>
    Order OrderOf(OrderId id);

    /// <summary>The open orders of <paramref name="instrument"/>, the oldest first.</summary>
    IReadOnlyList<OrderId> OpenOrdersOn(InstrumentId instrument);

    /// <summary>Exercises American options held, before their expiry.</summary>
    ExerciseRejection Exercise(InstrumentId contract, Quantity quantity);

    /// <summary>
    /// Moves the position to the next future, at the market, for each roll of <paramref name="schedule"/> due on
    /// <paramref name="day"/> or before. A roll under way is not sent twice.
    /// </summary>
    void Roll(RollSchedule schedule, DateOnly day);
}
