using Njord.Backtest.Replay;
using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Business.Tests.Backtest;

/// <summary>What a strategy would see of a replay: the last price, whether the market is open, and what came when.</summary>
internal sealed class PriceWatcher(IClock clock) : IReplayHandler
{
    private bool _isOpen;

    public List<string> Journal { get; } = [];

    public int BarsBeforeTheirEnd { get; private set; }

    public void OnBar(in Bar bar)
    {
        if (bar.End > clock.Now)
        {
            BarsBeforeTheirEnd++;
        }

        Journal.Add($"{Now} {bar.Period} {bar.Close} {(_isOpen ? "open" : "closed")}");
    }

    public void OnQuote(in Quote quote)
        => Journal.Add($"{Now} quote");

    public void OnTrade(in Trade trade)
        => Journal.Add($"{Now} trade {trade.Price}");

    public void OnExpiry(InstrumentId contract)
        => Journal.Add($"{Now} expiry {contract}");

    public void OnCorporateAction(CorporateAction action)
        => Journal.Add($"{Now} {action}");

    public void OnSessionOpened(TradingCalendarId calendar, SessionWindow session)
    {
        _isOpen = true;
        Journal.Add($"{Now} opening");
    }

    public void OnSessionClosed(TradingCalendarId calendar, SessionWindow session)
    {
        _isOpen = false;
        Journal.Add($"{Now} closing");
    }

    private string Now
        => clock.Now.ToDateTime().ToString("dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
