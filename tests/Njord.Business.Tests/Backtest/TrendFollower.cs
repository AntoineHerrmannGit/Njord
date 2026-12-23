using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Engine.Trading;
using Njord.Portfolio.Derivatives;

namespace Njord.Business.Tests.Backtest;

/// <summary>A simple strategy: holds a share after a day it rose, and sells everything after a day it fell.</summary>
internal sealed class TrendFollower(InstrumentId share, decimal quantity) : ITradingAgent
{
    private ITradingSession? _session;
    private Price _lastClose = Price.Undefined;

    public void OnStarted(ITradingSession session)
        => _session = session;

    public void OnBar(in Bar bar)
    {
        var held = _session!.Portfolio.PositionOn(share).Quantity;
        if (_lastClose.IsDefined && bar.Close > _lastClose && held == Quantity.Zero)
        {
            Trade(OrderSide.Buy, Quantity.FromDecimal(quantity));
        }
        else if (_lastClose.IsDefined && bar.Close < _lastClose && held.IsPositive)
        {
            Trade(OrderSide.Sell, held);
        }

        _lastClose = bar.Close;
    }

    public void OnQuote(in Quote quote)
    {
        // This strategy only looks at bars.
    }

    public void OnTrade(in Trade trade)
    {
        // This strategy only looks at bars.
    }

    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        // It reads its position rather than following its orders.
    }

    public void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
    {
        // It holds no derivative.
    }

    public void OnCorporateAction(CorporateAction action)
    {
        // A split divides the prices to come: the last close is divided too, so that it is not taken for a fall.
        if (action is Split split && _lastClose.IsDefined)
        {
            _lastClose = Price.FromDecimal(_lastClose.ToDecimal() / split.Ratio.Value);
        }
    }

    public void OnSessionOpened(TradingCalendarId calendar, SessionWindow session)
    {
        // It does not look at the hours.
    }

    public void OnSessionClosed(TradingCalendarId calendar, SessionWindow session)
    {
        // It does not look at the hours.
    }

    private void Trade(OrderSide side, Quantity size)
        => _session!.Submit(OrderRequest.Market(share, side, size, TimeInForce.Day));
}
