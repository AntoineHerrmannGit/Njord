using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Trading;

namespace Njord.Strategies;

/// <summary>
/// Base class of every strategy (STRAT-03). A strategy overrides the events it needs, declares its settings as
/// properties marked <see cref="Parameters.ParameterAttribute"/>, and keeps its state in its fields. It is told of one
/// event at a time, and sees nothing that was not known at that time.
/// </summary>
/// <remarks>
/// A strategy may use files, the network and threads; its author then answers for the reproducibility of its backtests.
/// The time is only read from <see cref="Clock"/>, and orders are only sent from inside an event, on its thread: a
/// strategy that computes elsewhere waits for the result, or uses it at a later event.
/// </remarks>
public abstract partial class Strategy
{
    /// <summary>
    /// Tells what is wrong between the parameters, such as a fast average slower than the slow one. Called before the
    /// start, once they are all set; each is already within its own bounds.
    /// </summary>
    protected internal virtual IEnumerable<string> CheckParameters()
        => [];

    #region Life of the strategy

    /// <summary>Trading starts; nothing happened yet, and there is no price.</summary>
    protected internal virtual void OnStarted()
    {
    }

    /// <summary>
    /// Trading is over: the place to close files, connections and threads. Also called after a failure, but not when
    /// <see cref="OnStarted"/> was never called. No order can be sent any more.
    /// </summary>
    protected internal virtual void OnStopped()
    {
    }

    #endregion

    #region Market data

    /// <summary>A bar is over. The orders were already compared with it, and the indicators followed include it.</summary>
    protected internal virtual void OnBar(in Bar bar)
    {
    }

    /// <summary>A quote was received.</summary>
    protected internal virtual void OnQuote(in Quote quote)
    {
    }

    /// <summary>A trade of the market was received.</summary>
    protected internal virtual void OnTrade(in Trade trade)
    {
    }

    /// <summary>A market opens.</summary>
    protected internal virtual void OnSessionOpened(MarketSession session)
    {
    }

    /// <summary>A market closes.</summary>
    protected internal virtual void OnSessionClosed(MarketSession session)
    {
    }

    /// <summary>
    /// A share is split, detaches a dividend… The portfolio already reflects it. Prices are never adjusted: those that
    /// come next are lower or higher for this reason alone. The indicators followed were restated for a change of capital,
    /// such as a split, not for a dividend.
    /// </summary>
    protected internal virtual void OnCorporateAction(CorporateAction action)
    {
    }

    #endregion

    #region Trading

    /// <summary>
    /// Something happened to an order of the strategy: accepted, filled, cancelled… The portfolio already reflects it.
    /// It may be called before the method that sent the order returns, when the order is rejected at once.
    /// </summary>
    /// <param name="order">Its new state.</param>
    /// <param name="orderEvent">What happened.</param>
    protected internal virtual void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
    }

    /// <summary>A future or an option held expired, was exercised or assigned. The portfolio already reflects it.</summary>
    protected internal virtual void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
    {
    }

    #endregion
}
