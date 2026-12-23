using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Trading;

namespace Njord.Strategies.Running;

/// <summary>
/// Drives one strategy through one session: whoever runs it tells the events here, one at a time. What the strategy
/// throws goes through: its caller decides what becomes of the session, and calls <see cref="Stop"/> in every case.
/// </summary>
public sealed class StrategyRunner
{
    private readonly Strategy _strategy;
    private readonly IStrategyContext _context;
    private readonly StrategyTurn _turn = new();
    private bool _isStarted;
    private bool _isStopped;

    /// <summary>Creates the runner of <paramref name="strategy"/> in the session behind <paramref name="context"/>.</summary>
    public StrategyRunner(Strategy strategy, IStrategyContext context)
    {
        ArgumentNullException.ThrowIfNull(strategy);
        ArgumentNullException.ThrowIfNull(context);
        _strategy = strategy;
        _context = context;
    }

    #region Life of the strategy

    /// <summary>Starts the strategy.</summary>
    /// <exception cref="InvalidOperationException">It was already started: a strategy keeps its state, so it trades one session only.</exception>
    public void Start()
    {
        if (_isStarted)
        {
            throw new InvalidOperationException("The strategy was already started.");
        }

        _isStarted = true;
        _strategy.Attach(new TurnCheckedContext(_context, _turn));
        var outer = BeginTurn();
        try
        {
            _strategy.OnStarted();
            _strategy.StartBricks();
        }
        finally
        {
            _turn.End(outer);
        }
    }

    /// <summary>Stops the strategy, once; does nothing when it was never started. It is not its turn: it can send no order.</summary>
    public void Stop()
    {
        if (!_isStarted || _isStopped)
        {
            return;
        }

        _isStopped = true;
        _strategy.OnStopped();
    }

    private int BeginTurn()
    {
        if (!_isStarted || _isStopped)
        {
            throw new InvalidOperationException("The strategy is not running: no event can be told to it.");
        }

        return _turn.Begin();
    }

    #endregion

    #region Market data

    /// <summary>Tells a bar; the indicators followed receive it first.</summary>
    public void Tell(in Bar bar)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.UpdateIndicators(in bar);
            _strategy.OnBar(in bar);
            _strategy.TellBricks(in bar);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    /// <summary>Tells a quote.</summary>
    public void Tell(in Quote quote)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.OnQuote(in quote);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    /// <summary>Tells a trade of the market.</summary>
    public void Tell(in Trade trade)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.OnTrade(in trade);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    /// <summary>Tells a corporate action; the indicators followed are restated first.</summary>
    public void Tell(CorporateAction action)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.RescaleIndicators(action);
            _strategy.OnCorporateAction(action);
            _strategy.TellBricks(action);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    /// <summary>Tells the opening of a market.</summary>
    public void TellOpening(MarketSession session)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.OnSessionOpened(session);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    /// <summary>Tells the closing of a market.</summary>
    public void TellClosing(MarketSession session)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.OnSessionClosed(session);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    #endregion

    #region Trading

    /// <summary>Tells what happened to an order, and its new state.</summary>
    public void Tell(in Order order, in OrderEvent orderEvent)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.OnOrderEvent(in order, in orderEvent);
            _strategy.TellBricks(in order, in orderEvent);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    /// <summary>Tells the end of a derivative.</summary>
    public void Tell(in DerivativeEvent derivativeEvent)
    {
        var outer = BeginTurn();
        try
        {
            _strategy.OnDerivativeEvent(in derivativeEvent);
            _strategy.TellBricks(in derivativeEvent);
        }
        finally
        {
            _turn.End(outer);
        }
    }

    #endregion
}
