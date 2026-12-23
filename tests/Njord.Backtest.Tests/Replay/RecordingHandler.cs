using Njord.Backtest.Replay;
using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Tests.Replay;

/// <summary>Writes down each event in a line: the time of the clock, then the event.</summary>
internal sealed class RecordingHandler(IClock clock) : IReplayHandler
{
    public List<string> Lines { get; } = [];

    public Action? OnEvent { get; init; }

    public void OnBar(in Bar bar)
        => Record($"bar {bar.Period} {bar.Instrument} {bar.Close}");

    public void OnQuote(in Quote quote)
        => Record($"quote {quote.Instrument} {quote.Bid}");

    public void OnTrade(in Trade trade)
        => Record($"trade {trade.Instrument} {trade.Price}");

    public void OnExpiry(InstrumentId contract)
        => Record($"expiry {contract}");

    public void OnCorporateAction(CorporateAction action)
        => Record($"{action.GetType().Name} {action.ExDate:dd}");

    public void OnSessionOpened(TradingCalendarId calendar, SessionWindow session)
        => Record($"open {calendar.Value}");

    public void OnSessionClosed(TradingCalendarId calendar, SessionWindow session)
        => Record($"close {calendar.Value}");

    private void Record(string text)
    {
        Lines.Add($"{clock.Now.ToDateTime():dd HH:mm:ss} {text}");
        OnEvent?.Invoke();
    }
}
