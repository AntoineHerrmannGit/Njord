using Njord.Backtest.Replay;
using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Benchmarks.Replay;

/// <summary>Counts the events of a replay, and does nothing else.</summary>
internal sealed class CountingHandler : IReplayHandler
{
    public long Count { get; private set; }

    public void OnBar(in Bar bar)
        => Count++;

    public void OnQuote(in Quote quote)
        => Count++;

    public void OnTrade(in Trade trade)
        => Count++;

    public void OnExpiry(InstrumentId contract)
        => Count++;

    public void OnCorporateAction(CorporateAction action)
        => Count++;

    public void OnSessionOpened(TradingCalendarId calendar, SessionWindow session)
        => Count++;

    public void OnSessionClosed(TradingCalendarId calendar, SessionWindow session)
        => Count++;
}
