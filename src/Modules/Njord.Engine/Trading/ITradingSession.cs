using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Portfolio;
using Njord.Portfolio.Derivatives;

namespace Njord.Engine.Trading;

/// <summary>What an agent can see and do while it trades.</summary>
public interface ITradingSession
{
    /// <summary>The current time: simulated in a backtest.</summary>
    Timestamp Now { get; }

    /// <summary>The positions and the cash.</summary>
    IPortfolioView Portfolio { get; }

    /// <summary>What defines <paramref name="instrument"/> for trading: lot, multiplier, expiry, calendar.</summary>
    /// <exception cref="ArgumentException">The instrument is not traded in the session.</exception>
    InstrumentSpec SpecOf(InstrumentId instrument);

    /// <summary>True when an order on <paramref name="instrument"/> could be filled now: not expired, and in session.</summary>
    /// <exception cref="ArgumentException">The instrument is not traded in the session.</exception>
    bool IsMarketOpen(InstrumentId instrument);

    /// <summary>
    /// Submits an order. When its terms are wrong it is rejected at once: the agent is told, and the order says why.
    /// </summary>
    OrderId Submit(in OrderRequest request);

    /// <summary>Changes an open order.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why the order is unchanged.</returns>
    OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment);

    /// <summary>Cancels an open order.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why there is nothing to cancel.</returns>
    OrderRejectionReason Cancel(OrderId id);

    /// <summary>Cancels every open order of <paramref name="instrument"/>.</summary>
    void CancelAll(InstrumentId instrument);

    /// <summary>The current state of an order.</summary>
    Order OrderOf(OrderId id);

    /// <summary>The open orders of <paramref name="instrument"/>, the oldest first.</summary>
    IReadOnlyList<OrderId> OpenOrdersOn(InstrumentId instrument);

    /// <summary>Exercises American options held, before their expiry.</summary>
    ExerciseRejection Exercise(InstrumentId contract, Quantity quantity);

    /// <summary>Gives what moves a position from a future to the next one, on the dates of <paramref name="schedule"/>.</summary>
    FutureRoller CreateRoller(RollSchedule schedule);
}
