using Njord.Backtest.Preparation;
using Njord.Backtest.Replay;
using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;
using Njord.Engine.Trading;
using Njord.Execution.Simulation;
using Njord.Portfolio;

namespace Njord.Backtest.Running;

/// <summary>
/// What happens at each event of a backtest, always in this order (architecture §5.1): the simulated venue compares it
/// with the orders already there, the portfolio is valued with it, then the agent sees it. An order is therefore never
/// filled by the data that led to it.
/// </summary>
internal sealed class BacktestLoop : IReplayHandler
{
    private readonly TradableUniverse _universe;
    private readonly TradingPortfolio _portfolio;
    private readonly AgentSession _session;
    private readonly SimulatedVenue _venue;
    private readonly BacktestRecorder _recorder;
    private readonly ITradingAgent _agent;
    private readonly IClock _clock;
    private readonly IProgress<BacktestProgress>? _progress;
    private readonly Dictionary<InstrumentId, MarketDataType> _priceData;
    private readonly HashSet<(InstrumentId Instrument, MarketDataType Type)> _watchedData;
    private readonly DayRange _days;
    private DateOnly? _day;
    private Timestamp _endOfDay = Timestamp.MinValue;

    /// <summary>Creates the loop of one backtest.</summary>
    public BacktestLoop(
        BacktestDefinition definition,
        TradableUniverse universe,
        TradingPortfolio portfolio,
        AgentSession session,
        SimulatedVenue venue,
        BacktestRecorder recorder,
        ITradingAgent agent,
        IClock clock,
        IProgress<BacktestProgress>? progress)
    {
        _universe = universe;
        _portfolio = portfolio;
        _session = session;
        _venue = venue;
        _recorder = recorder;
        _agent = agent;
        _clock = clock;
        _days = definition.Days;
        _progress = progress;
        _priceData = definition.PriceSeries.ToDictionary(pair => pair.Key, pair => pair.Value.Type);
        _watchedData = definition.WatchedSeries.Select(series => (series.Instrument, series.Type)).ToHashSet();
    }

    #region Market data

    /// <inheritdoc />
    public void OnBar(in Bar bar)
    {
        MoveToDay(endsPreviousDay: true);
        var type = MarketDataType.Bars(bar.Period);
        _venue.OnBar(in bar);
        Mark(bar.Instrument, type, bar.Close);
        if (_watchedData.Contains((bar.Instrument, type)))
        {
            _agent.OnBar(in bar);
        }
    }

    /// <inheritdoc />
    public void OnQuote(in Quote quote)
    {
        MoveToDay(endsPreviousDay: false);
        _venue.OnQuote(in quote);
        if (quote.Bid.IsDefined && quote.Ask.IsDefined)
        {
            // A position is worth the middle of the spread; a side alone tells nothing.
            Mark(quote.Instrument, MarketDataType.Quotes, new Price(quote.Bid.Raw + ((quote.Ask.Raw - quote.Bid.Raw) / 2)));
        }

        if (_watchedData.Contains((quote.Instrument, MarketDataType.Quotes)))
        {
            _agent.OnQuote(in quote);
        }
    }

    /// <inheritdoc />
    public void OnTrade(in Trade trade)
    {
        MoveToDay(endsPreviousDay: false);
        _venue.OnTrade(in trade);
        Mark(trade.Instrument, MarketDataType.Trades, trade.Price);
        if (_watchedData.Contains((trade.Instrument, MarketDataType.Trades)))
        {
            _agent.OnTrade(in trade);
        }
    }

    private void Mark(InstrumentId instrument, MarketDataType type, Price price)
    {
        if (_priceData[instrument] == type)
        {
            _portfolio.Mark(instrument, price);
        }
    }

    #endregion

    #region Sessions, expiries and corporate actions

    /// <inheritdoc />
    public void OnSessionOpened(TradingCalendarId calendar, SessionWindow session)
    {
        MoveToDay(endsPreviousDay: false);
        _agent.OnSessionOpened(calendar, session);
    }

    /// <inheritdoc />
    public void OnSessionClosed(TradingCalendarId calendar, SessionWindow session)
    {
        MoveToDay(endsPreviousDay: true);
        _venue.OnSessionClosed(calendar, session.Close);
        _portfolio.SettleFutures(calendar);
        _agent.OnSessionClosed(calendar, session);
    }

    /// <inheritdoc />
    public void OnExpiry(InstrumentId contract)
    {
        MoveToDay(endsPreviousDay: true);
        _session.Derivatives.Expire(contract);
    }

    /// <inheritdoc />
    public void OnCorporateAction(CorporateAction action)
    {
        MoveToDay(endsPreviousDay: false);
        var held = _universe.Specs.TryGetSlot(action.Instrument, out _) ? _portfolio.PositionOn(action.Instrument).Quantity : Quantity.Zero;
        _session.CorporateActions.Process(action);
        _recorder.OnCorporateAction(action, held);
        _agent.OnCorporateAction(action);
    }

    #endregion

    #region Days

    /// <summary>Values the last day; to be called once the replay is over.</summary>
    public void End()
    {
        if (_day is not null)
        {
            _recorder.EndDay(_day.Value);
        }
    }

    /// <summary>
    /// Ends the current day when the event belongs to a later one. What is known exactly at midnight, such as a daily
    /// bar, may still belong to the day that ends.
    /// </summary>
    private void MoveToDay(bool endsPreviousDay)
    {
        var now = _clock.Now;
        if (now < _endOfDay || (now == _endOfDay && endsPreviousDay))
        {
            return;
        }

        End();
        var day = WeekdayOf(DayRange.DayOf(endsPreviousDay ? new Timestamp(now.Nanoseconds - 1) : now));
        _day = day;

        // A Friday ends with Saturday, since Sunday belongs to Monday.
        _endOfDay = DayRange.StartOf(day.DayOfWeek == DayOfWeek.Friday ? day.AddDays(2) : day.AddDays(1));
        _portfolio.PayUntil(day);
        _progress?.Report(BacktestProgress.At(day, _days));
    }

    private static DateOnly WeekdayOf(DateOnly day)
        => day.DayOfWeek switch
        {
            DayOfWeek.Saturday => day.AddDays(-1),
            DayOfWeek.Sunday => day.AddDays(1),
            _ => day,
        };

    #endregion
}
