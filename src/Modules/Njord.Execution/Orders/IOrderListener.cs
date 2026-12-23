using Njord.Domain.Trading;

namespace Njord.Execution.Orders;

/// <summary>Is told of everything that happens to the orders, in order: the portfolio, the strategy, the journal.</summary>
public interface IOrderListener
{
    /// <summary><paramref name="orderEvent"/> happened, and left the order as <paramref name="order"/>.</summary>
    void OnOrderEvent(in Order order, in OrderEvent orderEvent);
}
