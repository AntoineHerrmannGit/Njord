using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;

namespace Njord.Strategies;

/// <summary>
/// The orders of a strategy. Unless told otherwise they end with the trading day, or with the next one when the market
/// is closed: a forgotten order never waits for weeks. They are only sent from inside an event, on its thread; anywhere else,
/// these methods throw an <see cref="InvalidOperationException"/>.
/// </summary>
public abstract partial class Strategy
{
    /// <summary>Buys at the market.</summary>
    protected OrderId Buy(InstrumentId instrument, Quantity quantity, TimeInForce timeInForce = TimeInForce.Day)
        => Submit(OrderRequest.Market(instrument, OrderSide.Buy, quantity, timeInForce));

    /// <summary>Sells at the market. Selling more than is held opens a short position.</summary>
    protected OrderId Sell(InstrumentId instrument, Quantity quantity, TimeInForce timeInForce = TimeInForce.Day)
        => Submit(OrderRequest.Market(instrument, OrderSide.Sell, quantity, timeInForce));

    /// <summary>Buys at <paramref name="limitPrice"/> or lower.</summary>
    protected OrderId BuyLimit(InstrumentId instrument, Quantity quantity, Price limitPrice, TimeInForce timeInForce = TimeInForce.Day)
        => Submit(OrderRequest.Limit(instrument, OrderSide.Buy, quantity, limitPrice, timeInForce));

    /// <summary>Sells at <paramref name="limitPrice"/> or higher.</summary>
    protected OrderId SellLimit(InstrumentId instrument, Quantity quantity, Price limitPrice, TimeInForce timeInForce = TimeInForce.Day)
        => Submit(OrderRequest.Limit(instrument, OrderSide.Sell, quantity, limitPrice, timeInForce));

    /// <summary>Buys at the market once it rises to <paramref name="stopPrice"/>.</summary>
    protected OrderId BuyStop(InstrumentId instrument, Quantity quantity, Price stopPrice, TimeInForce timeInForce = TimeInForce.Day)
        => Submit(OrderRequest.Stop(instrument, OrderSide.Buy, quantity, stopPrice, timeInForce));

    /// <summary>Sells at the market once it falls to <paramref name="stopPrice"/>.</summary>
    protected OrderId SellStop(InstrumentId instrument, Quantity quantity, Price stopPrice, TimeInForce timeInForce = TimeInForce.Day)
        => Submit(OrderRequest.Stop(instrument, OrderSide.Sell, quantity, stopPrice, timeInForce));

    /// <summary>
    /// Cancels the open orders of <paramref name="instrument"/>, then closes the position at the market.
    /// </summary>
    /// <returns>The order sent; null when nothing is held.</returns>
    protected OrderId? ClosePosition(InstrumentId instrument, TimeInForce timeInForce = TimeInForce.Day)
    {
        CancelAll(instrument);
        var held = PositionOn(instrument).Quantity;
        if (held == Quantity.Zero)
        {
            return null;
        }

        return held.IsPositive ? Sell(instrument, held, timeInForce) : Buy(instrument, -held, timeInForce);
    }

    /// <summary>Submits an order of any kind. When its terms are wrong it is rejected at once, and the strategy is told.</summary>
    protected OrderId Submit(in OrderRequest request)
        => Context.Submit(in request);

    /// <summary>Changes an open order.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why the order is unchanged.</returns>
    protected OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment)
        => Context.Amend(id, in amendment);

    /// <summary>Cancels an open order.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why there is nothing to cancel.</returns>
    protected OrderRejectionReason Cancel(OrderId id)
        => Context.Cancel(id);

    /// <summary>Cancels every open order of <paramref name="instrument"/>.</summary>
    protected void CancelAll(InstrumentId instrument)
    {
        // A copy: cancelling removes from the list.
        foreach (var order in Context.OpenOrdersOn(instrument).ToList())
        {
            Context.Cancel(order);
        }
    }

    /// <summary>Exercises American options held, before their expiry.</summary>
    /// <returns><see cref="ExerciseRejection.None"/> when done; otherwise why nothing was.</returns>
    protected ExerciseRejection Exercise(InstrumentId contract, Quantity quantity)
        => Context.Exercise(contract, quantity);

    /// <summary>
    /// Moves the position to the next future, at the market, for each roll of <paramref name="schedule"/> due on
    /// <paramref name="day"/> or before; to call every day, for example in <see cref="OnSessionOpened"/>.
    /// </summary>
    protected void Roll(RollSchedule schedule, DateOnly day)
        => Context.Roll(schedule, day);
}
