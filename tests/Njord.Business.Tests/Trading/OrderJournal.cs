using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Business.Tests.Trading;

/// <summary>Writes down every event of the orders, as the journal of a backtest or of a live session does.</summary>
internal sealed class OrderJournal : IOrderListener
{
    public List<OrderEvent> Events { get; } = [];

    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
        => Events.Add(orderEvent);
}
