using Njord.Domain.Chains;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Strategies;
using Njord.Strategies.Running;

namespace Njord.Business.Tests.Strategies;

/// <summary>
/// The smallest session a strategy can trade in: one share, daily bars, market orders filled at once at the last close,
/// and stops at the close of the bar that reaches them. The engine of the backtests takes its place in the application.
/// </summary>
internal sealed class PaperSession : IStrategyContext, IStrategyPortfolio, IStrategyLog
{
    private static readonly InstrumentId _apple = new(1);
    private static readonly Currency _dollar = new("USD");

    private readonly ReplayClock _clock = new(Timestamp.UnixEpoch);
    private readonly SortedDictionary<long, Order> _orders = [];
    private readonly StrategyRunner _runner;
    private decimal _cash = 10_000m;
    private Quantity _held;
    private Price _last = Price.Undefined;

    public PaperSession(Strategy strategy)
    {
        var rules = new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), 1m);
        var share = new Instrument(
            _apple, "Apple", new Venue("XNAS"), _dollar, QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch), rules, new EquityTerms(EquityKind.CommonStock));
        Instruments = [new StrategyInstrument(NjordSymbol.Parse("EQ:AAPL.US"), share)];
        _runner = new StrategyRunner(strategy, this);
        _runner.Start();
    }

    /// <summary>The fills and the messages, as the user reads them.</summary>
    public List<string> Journal { get; } = [];

    public IClock Clock
        => _clock;

    public IReadOnlyList<StrategyInstrument> Instruments { get; }

    public IStrategyPortfolio Portfolio
        => this;

    public IStrategyLog Log
        => this;

    public Currency BaseCurrency
        => _dollar;

    public IReadOnlyCollection<Money> Cash
        => [new Money(_cash, _dollar)];

    public IReadOnlyList<StrategyPosition> OpenPositions
        => _held == Quantity.Zero ? [] : [PositionOn(_apple)];

    public Money? TotalValue
        => new Money(_cash + ValueHeld, _dollar);

    private decimal ValueHeld
        => _held == Quantity.Zero ? 0m : _held.ToDecimal() * _last.ToDecimal();

    #region Market

    /// <summary>Plays one flat bar for each close, a day apart.</summary>
    public void Play(params decimal[] closes)
    {
        foreach (var close in closes)
        {
            _last = Price.FromDecimal(close);
            _clock.TryAdvanceTo(_clock.Now + TimeSpanNs.FromSeconds(86_400));
            foreach (var order in _orders.Values.Where(order => order.IsOpen && order.Request.StopPrice >= _last).ToList())
            {
                Tell(OrderEvent.Triggered(order.Id, _clock.Now));
                Fill(order.Id);
            }

            _runner.Tell(new Bar(_apple, BarPeriod.OneDay, _clock.Now, _last, _last, _last, _last, Quantity.FromDecimal(1_000m)));
        }
    }

    /// <summary>Splits the share: <paramref name="ratio"/> shares for each one held, at a price as many times lower.</summary>
    public void Split(int ratio)
    {
        _held *= ratio;
        _last = Price.FromDecimal(_last.ToDecimal() / ratio);
        _runner.Tell(new Split(_apple, new DateOnly(1970, 1, 5), _clock.Now, new ShareRatio(ratio, 1)));
    }

    public bool IsMarketOpen(InstrumentId instrument)
        => true;

    #endregion

    #region Orders

    public OrderId Submit(in OrderRequest request)
    {
        var id = new OrderId(_orders.Count + 1);
        Tell(OrderEvent.Submitted(id, _clock.Now, in request, Timestamp.MaxValue));
        Tell(OrderEvent.Accepted(id, _clock.Now));
        if (request.Type == OrderType.Market)
        {
            Fill(id);
        }

        return id;
    }

    public OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment)
    {
        Tell(OrderEvent.Amended(id, _clock.Now, amendment.ApplyTo(OrderOf(id).Request)));
        return OrderRejectionReason.None;
    }

    public OrderRejectionReason Cancel(OrderId id)
    {
        Tell(OrderEvent.Cancelled(id, _clock.Now));
        return OrderRejectionReason.None;
    }

    public Order OrderOf(OrderId id)
        => _orders[id.Value];

    public IReadOnlyList<OrderId> OpenOrdersOn(InstrumentId instrument)
        => _orders.Values.Where(order => order.IsOpen).Select(order => order.Id).ToList();

    public ExerciseRejection Exercise(InstrumentId contract, Quantity quantity)
        => ExerciseRejection.NotAnOption;

    public void Roll(RollSchedule schedule, DateOnly day)
        => throw new NotSupportedException();

    private void Fill(OrderId id)
    {
        var request = OrderOf(id).Request;
        var traded = request.Side == OrderSide.Buy ? request.Quantity : -request.Quantity;
        _held += traded;
        _cash -= traded.ToDecimal() * _last.ToDecimal();
        Journal.Add($"{request.Side} {request.Quantity} at {_last}");
        Tell(OrderEvent.Filled(id, _clock.Now, request.Quantity, _last, fees: 0m));
    }

    private void Tell(in OrderEvent orderEvent)
    {
        var id = orderEvent.Order.Value;
        _orders[id] = orderEvent.Kind == OrderEventKind.Submitted ? Order.From(in orderEvent) : _orders[id].After(in orderEvent);
        _runner.Tell(_orders[id], in orderEvent);
    }

    #endregion

    #region Portfolio

    public StrategyPosition PositionOn(InstrumentId instrument)
    {
        var none = Money.Zero(_dollar);
        return new StrategyPosition(instrument, _held, 0m, new Money(ValueHeld, _dollar), none, none);
    }

    public Price LastPriceOf(InstrumentId instrument)
        => _last;

    public Money? ConvertToBase(Money amount)
        => amount;

    #endregion

    public void Write(StrategyLogLevel level, string message)
        => Journal.Add($"{level}: {message}");
}
