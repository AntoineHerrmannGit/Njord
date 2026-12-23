using Njord.Domain.Chains;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Strategies.Tests;

/// <summary>
/// A session without market: it writes down what the strategy asks, keeps every order open, and holds the positions a
/// test gives it.
/// </summary>
internal sealed class FakeSession : IStrategyContext, IStrategyPortfolio, IStrategyLog
{
    public static readonly InstrumentId Apple = new(1);
    public static readonly InstrumentId Index = new(2);

    private readonly Dictionary<InstrumentId, Quantity> _held = [];
    private readonly Dictionary<OrderId, OrderRequest> _open = [];
    private long _lastOrder;

    public FakeSession()
    {
        var rules = new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.05m))), Quantity.FromDecimal(10m), 1m);
        Instruments = [Define(Apple, "EQ:AAPL.US", rules), Define(Index, "EQ:SPY.US", null)];
    }

    /// <summary>What the strategy asked and wrote, in order.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>Called when an order is submitted, before the strategy has its identifier.</summary>
    public Action<OrderId, OrderRequest>? AtSubmission { get; set; }

    public IClock Clock { get; } = new ReplayClock(Timestamp.UnixEpoch);

    public IReadOnlyList<StrategyInstrument> Instruments { get; }

    public IStrategyPortfolio Portfolio
        => this;

    public IStrategyLog Log
        => this;

    public Currency BaseCurrency
        => new("USD");

    public IReadOnlyCollection<Money> Cash
        => [new Money(1_000m, BaseCurrency)];

    public IReadOnlyList<StrategyPosition> OpenPositions
        => _held.Keys.Select(PositionOn).ToList();

    public Money? TotalValue
        => new Money(1_000m, BaseCurrency);

    public void Hold(InstrumentId instrument, decimal quantity)
        => _held[instrument] = Quantity.FromDecimal(quantity);

    public StrategyPosition PositionOn(InstrumentId instrument)
    {
        var none = Money.Zero(BaseCurrency);
        return new StrategyPosition(instrument, _held.GetValueOrDefault(instrument), 0m, none, none, none);
    }

    public Price LastPriceOf(InstrumentId instrument)
        => Price.Undefined;

    public Money? ConvertToBase(Money amount)
        => amount.Currency == BaseCurrency ? amount : null;

    public bool IsMarketOpen(InstrumentId instrument)
        => true;

    public OrderId Submit(in OrderRequest request)
    {
        var id = new OrderId(++_lastOrder);
        _open.Add(id, request);
        var prices = $"{(request.HasStop ? $" stop {request.StopPrice}" : "")}{(request.HasLimit ? $" limit {request.LimitPrice}" : "")}";
        Lines.Add($"{id}: {request.Side} {request.Quantity} of {request.Instrument} {request.TimeInForce}{prices}");
        AtSubmission?.Invoke(id, request);
        return id;
    }

    public OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment)
    {
        Lines.Add($"amend {id}");
        return OrderRejectionReason.None;
    }

    public OrderRejectionReason Cancel(OrderId id)
    {
        Lines.Add($"cancel {id}");
        return _open.Remove(id) ? OrderRejectionReason.None : OrderRejectionReason.UnknownOrder;
    }

    public Order OrderOf(OrderId id)
        => Order.From(OrderEvent.Submitted(id, Clock.Now, _open[id], Timestamp.MaxValue));

    public IReadOnlyList<OrderId> OpenOrdersOn(InstrumentId instrument)
        => _open.Where(order => order.Value.Instrument == instrument).Select(order => order.Key).ToList();

    public ExerciseRejection Exercise(InstrumentId contract, Quantity quantity)
    {
        Lines.Add($"exercise {quantity} of {contract}");
        return ExerciseRejection.NotAnOption;
    }

    public void Roll(RollSchedule schedule, DateOnly day)
        => Lines.Add($"roll on {day:yyyy-MM-dd}");

    public void Write(StrategyLogLevel level, string message)
        => Lines.Add($"{level}: {message}");

    private static StrategyInstrument Define(InstrumentId id, string symbol, TradingRules? rules)
    {
        var definition = new Instrument(
            id,
            symbol,
            new Venue("XNYS"),
            new Currency("USD"),
            QuoteConvention.Price,
            ValidityPeriod.Since(Timestamp.UnixEpoch),
            rules,
            new EquityTerms(EquityKind.CommonStock));
        return new StrategyInstrument(NjordSymbol.Parse(symbol), definition);
    }
}
