using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Engine.Trading;
using Njord.Portfolio.Derivatives;

namespace Njord.Engine.Agents;

/// <summary>
/// Buys the same value of each share or fund once its first price is known, and never sells. Dividends stay in cash.
/// </summary>
internal sealed class BuyAndHoldAgent : ITradingAgent
{
    private readonly HashSet<InstrumentId> _toBuy;
    private readonly decimal _shareOfEach;
    private ITradingSession? _session;
    private decimal _budgetOfEach;

    /// <summary>Creates an agent that invests the fraction <paramref name="invested"/> of the initial value in <paramref name="shares"/>.</summary>
    public BuyAndHoldAgent(IReadOnlyCollection<InstrumentId> shares, decimal invested)
    {
        _toBuy = shares.ToHashSet();
        _shareOfEach = invested / shares.Count;
    }

    /// <inheritdoc />
    public void OnStarted(ITradingSession session)
    {
        _session = session;
        _budgetOfEach = session.Portfolio.Value().Total.Amount * _shareOfEach;
    }

    /// <inheritdoc />
    public void OnBar(in Bar bar)
        => BuyOnce(bar.Instrument, bar.Close);

    /// <inheritdoc />
    public void OnTrade(in Trade trade)
        => BuyOnce(trade.Instrument, trade.Price);

    /// <inheritdoc />
    public void OnQuote(in Quote quote)
    {
        if (quote.Ask.IsDefined)
        {
            BuyOnce(quote.Instrument, quote.Ask);
        }
    }

    /// <summary>Buys as many whole lots as the budget allows; waits for the next price while the currency has no rate.</summary>
    private void BuyOnce(InstrumentId instrument, Price price)
    {
        if (!_toBuy.Contains(instrument))
        {
            return;
        }

        var lot = _session!.SpecOf(instrument).LotSize;
        var position = _session.Portfolio.PositionOn(instrument);
        var valueOfLot = new Money(position.AmountOf(lot, price.ToDecimal()), position.Currency);
        if (!_session.Portfolio.TryConvertToBase(valueOfLot, out var converted) || converted.Amount <= 0m)
        {
            return;
        }

        _toBuy.Remove(instrument);
        var lots = (long)decimal.Floor(_budgetOfEach / converted.Amount);
        if (lots > 0)
        {
            _session.Submit(OrderRequest.Market(instrument, OrderSide.Buy, lot * lots, TimeInForce.GoodTillCancelled));
        }
    }

    /// <inheritdoc />
    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        // An order is sent once, whatever becomes of it.
    }

    /// <inheritdoc />
    public void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
    {
        // It holds no derivative.
    }

    /// <inheritdoc />
    public void OnCorporateAction(CorporateAction action)
    {
        // The portfolio follows splits and dividends by itself.
    }

    /// <inheritdoc />
    public void OnSessionOpened(TradingCalendarId calendar, SessionWindow session)
    {
        // An order sent while the market is closed waits for its opening.
    }

    /// <inheritdoc />
    public void OnSessionClosed(TradingCalendarId calendar, SessionWindow session)
    {
        // It never sells.
    }
}
