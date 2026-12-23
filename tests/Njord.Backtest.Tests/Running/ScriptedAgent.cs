using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Trading;
using Njord.Engine.Trading;
using Njord.Portfolio.Derivatives;

namespace Njord.Backtest.Tests.Running;

/// <summary>Does what a test tells it at each bar, and writes down what it is told of.</summary>
internal sealed class ScriptedAgent : ITradingAgent
{
    private ITradingSession? _session;

    public Action<ITradingSession, Bar>? AtBar { get; init; }

    public Action<ITradingSession>? AtStart { get; init; }

    public List<string> Lines { get; } = [];

    private ITradingSession Session
        => _session ?? throw new InvalidOperationException("The agent was told of an event before the start.");

    public void OnStarted(ITradingSession session)
    {
        _session = session;
        AtStart?.Invoke(session);
    }

    public void OnBar(in Bar bar)
    {
        Write($"bar {bar.Period} {bar.Instrument} {bar.Close}");
        AtBar?.Invoke(Session, bar);
    }

    public void OnQuote(in Quote quote)
        => Write($"quote {quote.Instrument}");

    public void OnTrade(in Trade trade)
        => Write($"trade {trade.Instrument}");

    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        if (orderEvent.Kind == OrderEventKind.Filled)
        {
            Write($"filled {orderEvent.Quantity} at {orderEvent.Price}, holding {Session.Portfolio.PositionOn(order.Request.Instrument).Quantity}");
        }
    }

    public void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
        => Write($"{derivativeEvent.Kind} {derivativeEvent.Instrument}");

    public void OnCorporateAction(CorporateAction action)
        => Write($"{action.GetType().Name}, holding {Session.Portfolio.PositionOn(action.Instrument).Quantity}");

    public void OnSessionOpened(TradingCalendarId calendar, SessionWindow session)
        => Write("open");

    public void OnSessionClosed(TradingCalendarId calendar, SessionWindow session)
        => Write("close");

    private void Write(string line)
        => Lines.Add($"{Session.Now.ToDateTime():dd HH:mm} {line}");
}
