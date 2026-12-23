using Njord.Domain.CorporateActions;
using Njord.Execution.Orders;
using Njord.Portfolio.Derivatives;

namespace Njord.Portfolio;

/// <summary>
/// Makes a corporate action happen, when its ex-date starts: the portfolio receives what it is entitled to, and
/// the open orders on a share whose capital changes are cancelled, because their prices and quantities no longer mean
/// the same thing. A stop at 400 would sell at once after a 4:1 split. The options on this share are closed.
/// </summary>
public sealed class CorporateActionProcessor
{
    private readonly TradingPortfolio _portfolio;
    private readonly OrderManager _orders;
    private readonly DerivativeProcessor _derivatives;

    /// <summary>Creates a processor.</summary>
    public CorporateActionProcessor(TradingPortfolio portfolio, OrderManager orders, DerivativeProcessor derivatives)
    {
        _portfolio = portfolio;
        _orders = orders;
        _derivatives = derivatives;
    }

    /// <summary>Applies <paramref name="action"/>, the portfolio first: a strategy told of a cancellation sees the new position.</summary>
    public void Process(CorporateAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (action is CashDividend dividend)
        {
            _derivatives.AssignBefore(dividend);
        }

        _portfolio.Apply(action);
        if (!action.IsCapitalChange)
        {
            return;
        }

        _orders.CancelAll(action.Instrument);
        _derivatives.CloseOptionsOn(action.Instrument);
    }
}
