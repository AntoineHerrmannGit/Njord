using Njord.Domain.Trading;

namespace Njord.Strategies.Bricks.Trading;

/// <summary>Sends the orders of the bricks of one instrument, and tells the user when one is refused.</summary>
internal sealed class BrickOrders(IStrategyContext context, StrategyInstrument instrument)
{
    private readonly HashSet<OrderId> _sent = [];

    /// <summary>Sends an order.</summary>
    public OrderId Send(in OrderRequest request)
    {
        var id = context.Submit(in request);
        var order = context.OrderOf(id);
        if (order.IsOpen)
        {
            _sent.Add(id);
        }
        else if (order.Status == OrderStatus.Rejected)
        {
            TellRejection(in order);
        }

        return id;
    }

    /// <summary>Learns what happened to an order: a venue may refuse it later than at its submission.</summary>
    public void OnOrderEvent(in Order order)
    {
        if (order.IsOpen || !_sent.Remove(order.Id))
        {
            return;
        }

        if (order.Status == OrderStatus.Rejected)
        {
            TellRejection(in order);
        }
    }

    private void TellRejection(in Order order)
        => context.Log.Write(
            StrategyLogLevel.Warning,
            $"{instrument.Symbol}: the order to {order.Request.Side} {order.Request.Quantity} ({order.Request.Type}) is refused: {order.RejectionReason}.");
}
