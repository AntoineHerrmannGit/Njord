using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Portfolio.Derivatives;

/// <summary>
/// Moves a position from a future to the next one, on the dates of a <see cref="RollSchedule"/>: it sells one and buys
/// the other at the market, so the roll pays the spread and the commissions of both. A strategy chooses to use it.
/// </summary>
public sealed class FutureRoller
{
    private readonly TradingPortfolio _portfolio;
    private readonly OrderManager _orders;
    private readonly RollSchedule _schedule;
    private readonly Dictionary<InstrumentId, OrderId> _closingOrders = [];

    /// <summary>Creates a roller for one product.</summary>
    public FutureRoller(TradingPortfolio portfolio, OrderManager orders, RollSchedule schedule)
    {
        _portfolio = portfolio;
        _orders = orders;
        _schedule = schedule;
    }

    /// <summary>
    /// Sends the orders of the rolls due on <paramref name="day"/>, a trading day, or before. The other orders on the
    /// contract left are cancelled: a stop would open a position on it. A roll under way is not sent twice.
    /// </summary>
    public void RollOn(DateOnly day)
    {
        foreach (var roll in _schedule.Rolls)
        {
            var isUnderWay = _closingOrders.TryGetValue(roll.From, out var closingOrder) && _orders[closingOrder].IsOpen;
            var held = _portfolio.PositionOn(roll.From).Quantity;
            if (roll.Date > day || isUnderWay || held == Quantity.Zero)
            {
                continue;
            }

            _orders.CancelAll(roll.From);
            var closingSide = held.IsPositive ? OrderSide.Sell : OrderSide.Buy;
            var openingSide = held.IsPositive ? OrderSide.Buy : OrderSide.Sell;
            var size = Quantity.Abs(held);
            _closingOrders[roll.From] = _orders.Submit(OrderRequest.Market(roll.From, closingSide, size, TimeInForce.GoodTillCancelled));
            _orders.Submit(OrderRequest.Market(roll.To, openingSide, size, TimeInForce.GoodTillCancelled));
        }
    }
}
