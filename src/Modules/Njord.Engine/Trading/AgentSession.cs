using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Engine.Instruments;
using Njord.Execution.Orders;
using Njord.Portfolio;
using Njord.Portfolio.Derivatives;

namespace Njord.Engine.Trading;

/// <summary>
/// Ties the orders, the portfolio and the agent together. Each event of an order reaches the portfolio, then the
/// journal, then the agent, which therefore decides on up-to-date positions. For one thread.
/// </summary>
public sealed class AgentSession : ITradingSession, IOrderListener, IDerivativeListener
{
    private readonly TradableUniverse _universe;
    private readonly TradingPortfolio _portfolio;
    private readonly ITradingAgent _agent;
    private readonly IClock _clock;
    private readonly IOrderListener _orderJournal;
    private readonly IDerivativeListener _derivativeJournal;

    /// <summary>Creates a session; the agent is told nothing before <see cref="Start"/>.</summary>
    /// <param name="universe">The instruments traded.</param>
    /// <param name="instruments">Their full definitions.</param>
    /// <param name="portfolio">The portfolio at the start.</param>
    /// <param name="settings">How the derivatives end.</param>
    /// <param name="agent">What decides.</param>
    /// <param name="clock">The time.</param>
    /// <param name="orderJournal">Keeps the events of the orders.</param>
    /// <param name="derivativeJournal">Keeps the ends of the derivatives.</param>
    public AgentSession(
        TradableUniverse universe,
        IReadOnlyList<Instrument> instruments,
        TradingPortfolio portfolio,
        DerivativeSettings settings,
        ITradingAgent agent,
        IClock clock,
        IOrderListener orderJournal,
        IDerivativeListener derivativeJournal)
    {
        ArgumentNullException.ThrowIfNull(universe);
        _universe = universe;
        _portfolio = portfolio;
        _agent = agent;
        _clock = clock;
        _orderJournal = orderJournal;
        _derivativeJournal = derivativeJournal;
        Orders = new OrderManager(clock, new OrderChecker(universe.Specs, universe.TickTables, universe.Sessions), this);
        Derivatives = new DerivativeProcessor(portfolio, Orders, instruments, this, settings);
        CorporateActions = new CorporateActionProcessor(portfolio, Orders, Derivatives);
    }

    #region Events of the session

    /// <summary>The orders, for the venue.</summary>
    public OrderManager Orders { get; }

    /// <summary>The ends of the futures and options.</summary>
    public DerivativeProcessor Derivatives { get; }

    /// <summary>The corporate actions.</summary>
    public CorporateActionProcessor CorporateActions { get; }

    /// <summary>Tells the agent that trading starts.</summary>
    public void Start()
        => _agent.OnStarted(this);

    /// <inheritdoc />
    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        _portfolio.OnOrderEvent(in order, in orderEvent);
        _orderJournal.OnOrderEvent(in order, in orderEvent);
        _agent.OnOrderEvent(in order, in orderEvent);
    }

    /// <inheritdoc />
    public void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
    {
        _derivativeJournal.OnDerivativeEvent(in derivativeEvent);
        _agent.OnDerivativeEvent(in derivativeEvent);
    }

    #endregion

    #region What the agent sees

    /// <inheritdoc />
    public Timestamp Now
        => _clock.Now;

    /// <inheritdoc />
    public IPortfolioView Portfolio
        => _portfolio;

    /// <inheritdoc />
    public InstrumentSpec SpecOf(InstrumentId instrument)
        => _universe.Specs.TryGetSlot(instrument, out var slot)
            ? _universe.Specs[slot]
            : throw new ArgumentException($"{instrument} is not traded in the session.", nameof(instrument));

    /// <inheritdoc />
    public bool IsMarketOpen(InstrumentId instrument)
    {
        var spec = SpecOf(instrument);
        return _universe.IsTradableAt(in spec, Now);
    }

    /// <inheritdoc />
    public Order OrderOf(OrderId id)
        => Orders[id];

    /// <inheritdoc />
    public IReadOnlyList<OrderId> OpenOrdersOn(InstrumentId instrument)
    {
        var openOrders = new List<OrderId>();
        Orders.CopyOpenOrders(instrument, openOrders);
        return openOrders;
    }

    #endregion

    #region What the agent does

    /// <inheritdoc />
    public OrderId Submit(in OrderRequest request)
        => Orders.Submit(in request);

    /// <inheritdoc />
    public OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment)
        => Orders.Amend(id, in amendment);

    /// <inheritdoc />
    public OrderRejectionReason Cancel(OrderId id)
        => Orders.Cancel(id);

    /// <inheritdoc />
    public void CancelAll(InstrumentId instrument)
        => Orders.CancelAll(instrument);

    /// <inheritdoc />
    public ExerciseRejection Exercise(InstrumentId contract, Quantity quantity)
        => Derivatives.Exercise(contract, quantity);

    /// <inheritdoc />
    public FutureRoller CreateRoller(RollSchedule schedule)
        => new(_portfolio, Orders, schedule);

    #endregion
}
