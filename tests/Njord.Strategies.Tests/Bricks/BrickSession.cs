using Njord.Domain.Chains;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Strategies.Running;

namespace Njord.Strategies.Tests.Bricks;

/// <summary>
/// A small market that fills as the backtest does: market orders at the next opening, then stops, then limits, each fill
/// told at once. As it, it never adjusts an open order for a split.
/// </summary>
internal sealed class BrickSession : IStrategyContext, IStrategyPortfolio, IStrategyLog
{
    public static readonly InstrumentId Apple = new(1);
    public static readonly InstrumentId Index = new(2);

    private readonly ReplayClock _clock = new(Timestamp.UnixEpoch);
    private readonly SortedDictionary<long, Order> _orders = [];
    private readonly Dictionary<InstrumentId, Quantity> _held = [];
    private readonly Dictionary<InstrumentId, Price> _last = [];
    private readonly StrategyRunner _runner;
    private decimal _cash = 10_000m;

    public BrickSession(Strategy strategy, decimal alreadyHeld = 0m)
    {
        _held[Apple] = Quantity.FromDecimal(alreadyHeld);
        _runner = new StrategyRunner(strategy, this);
        _runner.Start();
    }

    /// <summary>The fills, and what the strategy wrote.</summary>
    public List<string> Journal { get; } = [];

    /// <summary>The fills alone.</summary>
    public IEnumerable<string> Fills
        => Journal.Where(line => line.StartsWith("Buy", StringComparison.Ordinal) || line.StartsWith("Sell", StringComparison.Ordinal));

    /// <summary>The open orders, as in <c>Sell 10 stop 95</c>.</summary>
    public IEnumerable<string> OpenOrders
        => _orders.Values.Where(order => order.IsOpen).Select(Describe);

    /// <summary>When set, the total value of the portfolio is not known.</summary>
    public bool IsValueUnknown { get; set; }

    /// <summary>When set, every order is refused.</summary>
    public bool IsRefusing { get; set; }

    public IClock Clock
        => _clock;

    public IReadOnlyList<StrategyInstrument> Instruments { get; } = [Define(Apple, "EQ:AAPL.US"), Define(Index, "EQ:SPY.US")];

    public IStrategyPortfolio Portfolio
        => this;

    public IStrategyLog Log
        => this;

    public Currency BaseCurrency
        => new("USD");

    public IReadOnlyCollection<Money> Cash
        => [new Money(_cash, BaseCurrency)];

    public IReadOnlyList<StrategyPosition> OpenPositions
        => throw new NotSupportedException();

    public Money? TotalValue
        => IsValueUnknown ? null : new Money(_cash + _held.Sum(held => ValueOf(held.Key, held.Value)), BaseCurrency);

    public decimal Held
        => _held[Apple].ToDecimal();

    #region Market

    /// <summary>Plays a flat bar of Apple for each price.</summary>
    public void Play(params decimal[] prices)
    {
        foreach (var price in prices)
        {
            PlayBar(price, price, price, price);
        }
    }

    public void PlayBar(decimal open, decimal high, decimal low, decimal close, InstrumentId? instrument = null, BarPeriod? period = null)
    {
        var id = instrument ?? Apple;
        _clock.TryAdvanceTo(_clock.Now + TimeSpanNs.FromSeconds(86_400));
        FillMarketOrders(id, open);
        FillStops(id, open, high, low);
        FillLimits(id, open, high, low);
        _last[id] = Price.FromDecimal(close);
        _runner.Tell(new Bar(
            id,
            period ?? BarPeriod.OneDay,
            _clock.Now,
            Price.FromDecimal(open),
            Price.FromDecimal(high),
            Price.FromDecimal(low),
            Price.FromDecimal(close),
            Quantity.FromDecimal(100m)));
    }

    public void Split(int received, int held)
    {
        var ratio = new ShareRatio(received, held);
        _held[Apple] = ratio.Apply(_held.GetValueOrDefault(Apple));
        _last[Apple] = Price.FromDecimal(_last[Apple].ToDecimal() / ratio.Value);
        _runner.Tell(new Split(Apple, new DateOnly(2026, 12, 14), _clock.Now, ratio));
    }

    public void Tell(CorporateAction action)
        => _runner.Tell(action);

    public bool IsMarketOpen(InstrumentId instrument)
        => true;

    private void FillMarketOrders(InstrumentId instrument, decimal open)
    {
        foreach (var order in OpenOn(instrument).Where(order => order.Request.Type == OrderType.Market))
        {
            Fill(order.Id, open);
        }
    }

    private void FillStops(InstrumentId instrument, decimal open, decimal high, decimal low)
    {
        foreach (var order in OpenOn(instrument).Where(order => order.Request.HasStop))
        {
            var stop = order.Request.StopPrice.ToDecimal();
            var isSell = order.Request.Side == OrderSide.Sell;
            if (IsStillOpen(order.Id) && (isSell ? low <= stop : high >= stop))
            {
                Tell(OrderEvent.Triggered(order.Id, _clock.Now));
                Fill(order.Id, isSell ? Math.Min(open, stop) : Math.Max(open, stop));
            }
        }
    }

    private void FillLimits(InstrumentId instrument, decimal open, decimal high, decimal low)
    {
        foreach (var order in OpenOn(instrument).Where(order => order.Request.HasLimit))
        {
            var limit = order.Request.LimitPrice.ToDecimal();
            var isSell = order.Request.Side == OrderSide.Sell;
            if (IsStillOpen(order.Id) && (isSell ? high >= limit : low <= limit))
            {
                Fill(order.Id, isSell ? Math.Max(open, limit) : Math.Min(open, limit));
            }
        }
    }

    #endregion

    #region Orders

    /// <summary>Fills a part of the oldest order, or all that is left of it.</summary>
    public void FillOldest(decimal price, decimal? quantity = null)
        => Fill(_orders.Values.First(order => order.IsOpen).Id, price, quantity);

    public OrderId Submit(in OrderRequest request)
    {
        var id = new OrderId(_orders.Count + 1);
        Tell(OrderEvent.Submitted(id, _clock.Now, in request, Timestamp.MaxValue));
        Tell(IsRefusing ? OrderEvent.Rejected(id, _clock.Now, OrderRejectionReason.MarketClosed) : OrderEvent.Accepted(id, _clock.Now));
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
        => OpenOn(instrument).Select(order => order.Id).ToList();

    public ExerciseRejection Exercise(InstrumentId contract, Quantity quantity)
        => throw new NotSupportedException();

    public void Roll(RollSchedule schedule, DateOnly day)
        => throw new NotSupportedException();

    private List<Order> OpenOn(InstrumentId instrument)
        => _orders.Values.Where(order => order.IsOpen && order.Request.Instrument == instrument).ToList();

    private bool IsStillOpen(OrderId id)
        => OrderOf(id).IsOpen;

    private void Fill(OrderId id, decimal price, decimal? quantity = null)
    {
        var order = OrderOf(id);
        var filled = quantity is null ? order.RemainingQuantity : Quantity.FromDecimal(quantity.Value);
        var signed = order.Request.Side == OrderSide.Buy ? filled : -filled;
        var instrument = order.Request.Instrument;
        _held[instrument] = _held.GetValueOrDefault(instrument) + signed;
        _last[instrument] = Price.FromDecimal(price);
        _cash -= signed.ToDecimal() * price;
        Journal.Add($"{order.Request.Side} {filled} at {Price.FromDecimal(price)}");
        Tell(OrderEvent.Filled(id, _clock.Now, filled, Price.FromDecimal(price), fees: 0m));
    }

    private void Tell(in OrderEvent orderEvent)
    {
        var id = orderEvent.Order.Value;
        _orders[id] = orderEvent.Kind == OrderEventKind.Submitted ? Order.From(in orderEvent) : _orders[id].After(in orderEvent);
        _runner.Tell(_orders[id], in orderEvent);
    }

    private static string Describe(Order order)
    {
        var request = order.Request;
        var price = request.HasStop ? $"stop {request.StopPrice}" : request.HasLimit ? $"limit {request.LimitPrice}" : "market";
        return $"{request.Side} {order.RemainingQuantity} {price}";
    }

    #endregion

    #region Portfolio

    public StrategyPosition PositionOn(InstrumentId instrument)
    {
        var none = Money.Zero(BaseCurrency);
        return new StrategyPosition(instrument, _held.GetValueOrDefault(instrument), 0m, none, none, none);
    }

    public Price LastPriceOf(InstrumentId instrument)
        => _last.GetValueOrDefault(instrument, Price.Undefined);

    public Money? ConvertToBase(Money amount)
        => amount;

    private decimal ValueOf(InstrumentId instrument, Quantity quantity)
        => quantity == Quantity.Zero ? 0m : quantity.ToDecimal() * _last[instrument].ToDecimal();

    #endregion

    public void Write(StrategyLogLevel level, string message)
        => Journal.Add($"{level}: {message}");

    private static StrategyInstrument Define(InstrumentId id, string symbol)
    {
        var rules = new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), 1m);
        var definition = new Instrument(
            id, symbol, new Venue("XNYS"), new Currency("USD"), QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch), rules, new EquityTerms(EquityKind.CommonStock));
        return new StrategyInstrument(NjordSymbol.Parse(symbol), definition);
    }
}
