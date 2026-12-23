using Njord.Domain.CorporateActions;
using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Portfolio;

/// <summary>
/// Makes a corporate action happen, when its ex-date starts: the portfolio receives what it is entitled to, and
/// the open orders on a share whose capital changes are cancelled, because their prices and quantities no longer mean
/// the same thing. A stop at 400 would sell at once after a 4:1 split.
/// </summary>
public sealed class CorporateActionProcessor
{
    private readonly TradingPortfolio _portfolio;
    private readonly OrderManager _orders;
    private readonly List<OrderId> _openOrders = [];

    /// <summary>Creates a processor.</summary>
    public CorporateActionProcessor(TradingPortfolio portfolio, OrderManager orders)
    {
        _portfolio = portfolio;
        _orders = orders;
    }

    /// <summary>Applies <paramref name="action"/>, the portfolio first: a strategy told of a cancellation sees the new position.</summary>
    public void Process(CorporateAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _portfolio.Apply(action);
        if (!action.IsCapitalChange)
        {
            return;
        }

        _orders.CopyOpenOrders(action.Instrument, _openOrders);
        foreach (var id in _openOrders)
        {
            if (_orders[id].IsOpen)
            {
                _orders.Cancel(id);
            }
        }
    }
}
