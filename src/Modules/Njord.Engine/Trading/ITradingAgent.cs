using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Trading;
using Njord.Portfolio.Derivatives;

namespace Njord.Engine.Trading;

/// <summary>
/// What decides: a strategy, whatever it is written in. It is told what happens, one event at a time and never
/// concurrently, and acts through its session. It sees nothing that was not known at that time, and cannot tell a
/// backtest from live trading.
/// </summary>
public interface ITradingAgent
{
    /// <summary>Trading starts; nothing happened yet. The agent keeps <paramref name="session"/> to send orders.</summary>
    void OnStarted(ITradingSession session);

    /// <summary>A bar is over. The orders were already compared with it.</summary>
    void OnBar(in Bar bar);

    /// <summary>A quote was received.</summary>
    void OnQuote(in Quote quote);

    /// <summary>A trade was received.</summary>
    void OnTrade(in Trade trade);

    /// <summary>
    /// Something happened to an order: accepted, filled, cancelled… The portfolio already reflects it.
    /// <paramref name="order"/> is its new state.
    /// </summary>
    void OnOrderEvent(in Order order, in OrderEvent orderEvent);

    /// <summary>A future or an option held expired, was exercised or assigned. The portfolio already reflects it.</summary>
    void OnDerivativeEvent(in DerivativeEvent derivativeEvent);

    /// <summary>
    /// A share is split, detaches a dividend… The portfolio already reflects it. Prices are never adjusted: those that
    /// come next are lower or higher for this reason alone, and an agent that compares them with older ones must know it.
    /// </summary>
    void OnCorporateAction(CorporateAction action);

    /// <summary>A session of a market opens.</summary>
    void OnSessionOpened(TradingCalendarId calendar, SessionWindow session);

    /// <summary>A session of a market closes.</summary>
    void OnSessionClosed(TradingCalendarId calendar, SessionWindow session);
}
