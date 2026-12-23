using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;

namespace Njord.Strategies.Bricks.Trading;

/// <summary>An order left in the market to close the position: the stop, or the target.</summary>
internal sealed class RestingOrder(IStrategyContext context, BrickOrders orders, InstrumentId instrument, bool isStop)
{
    private OrderId? _order;

    /// <summary>Makes the order close <paramref name="held"/> at <paramref name="price"/>: sends it, or changes it if needed.</summary>
    public void Place(Quantity held, Price price)
    {
        var side = held.IsPositive ? OrderSide.Sell : OrderSide.Buy;
        var quantity = Quantity.Abs(held);
        if (_order is not null)
        {
            var current = context.OrderOf(_order.Value);
            var isBeingFilled = current.IsOpen && current.IsTriggered;
            if (isBeingFilled || TryChange(in current, side, quantity, price))
            {
                return;
            }

            context.Cancel(current.Id);
        }

        _order = orders.Send(isStop
            ? OrderRequest.Stop(instrument, side, quantity, price, TimeInForce.GoodTillCancelled)
            : OrderRequest.Limit(instrument, side, quantity, price, TimeInForce.GoodTillCancelled));
    }

    /// <summary>Takes the order out of the market, if it is still there.</summary>
    public void Withdraw()
    {
        if (_order is not null && context.OrderOf(_order.Value).IsOpen)
        {
            context.Cancel(_order.Value);
        }

        _order = null;
    }

    private bool TryChange(in Order current, OrderSide side, Quantity quantity, Price price)
    {
        if (!current.IsOpen || current.Request.Side != side)
        {
            return false;
        }

        var currentPrice = isStop ? current.Request.StopPrice : current.Request.LimitPrice;
        if (currentPrice == price && current.RemainingQuantity == quantity)
        {
            return true;
        }

        var total = current.FilledQuantity + quantity;
        var amendment = isStop ? new OrderAmendment(total, StopPrice: price) : new OrderAmendment(total, LimitPrice: price);
        return context.Amend(current.Id, in amendment) == OrderRejectionReason.None;
    }
}
