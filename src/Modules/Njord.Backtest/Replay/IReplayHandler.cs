using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Backtest.Replay;

/// <summary>
/// Receives the events of a <see cref="MarketReplay"/>, one at a time and never concurrently, each at the instant it
/// became known: the clock of the replay already shows it.
/// </summary>
public interface IReplayHandler
{
    /// <summary>A bar is over, and known from now on.</summary>
    void OnBar(in Bar bar);

    /// <summary>A quote was received.</summary>
    void OnQuote(in Quote quote);

    /// <summary>A trade was received.</summary>
    void OnTrade(in Trade trade);

    /// <summary>A future or an option expires: its last prices, and those of its underlying, were delivered.</summary>
    void OnExpiry(InstrumentId contract);

    /// <summary>A corporate action takes effect, before the first price of its ex-date.</summary>
    void OnCorporateAction(CorporateAction action);

    /// <summary>
    /// A session opens. A session already open when the replay starts is told at the start; its window then opens
    /// earlier than now.
    /// </summary>
    void OnSessionOpened(TradingCalendarId calendar, SessionWindow session);

    /// <summary>A session closes. The bars that end at the close were delivered just before.</summary>
    void OnSessionClosed(TradingCalendarId calendar, SessionWindow session);
}
