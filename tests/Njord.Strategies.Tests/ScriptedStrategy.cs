using Njord.Analytics.Indicators;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;

namespace Njord.Strategies.Tests;

/// <summary>Writes down the events it is told of, and does what a test asks at each bar.</summary>
internal sealed class ScriptedStrategy : Strategy
{
    public Action<ScriptedStrategy>? AtBar { get; init; }

    public Action<ScriptedStrategy>? AtStart { get; init; }

    public List<string> Events { get; } = [];

    public void BuyNow(InstrumentId instrument, decimal quantity)
        => Buy(instrument, Quantity.FromDecimal(quantity));

    public void SendEveryKind(InstrumentId instrument)
    {
        var ten = Quantity.FromDecimal(10m);
        var price = Price.FromDecimal(5m);
        Buy(instrument, ten);
        Sell(instrument, ten, TimeInForce.ImmediateOrCancel);
        BuyLimit(instrument, ten, price);
        SellLimit(instrument, ten, price, TimeInForce.GoodTillCancelled);
        BuyStop(instrument, ten, price);
        SellStop(instrument, ten, price);
    }

    public OrderId? Close(InstrumentId instrument)
        => ClosePosition(instrument);

    public void ActOtherwise(OrderId order)
    {
        Amend(order, new OrderAmendment(Quantity.FromDecimal(20m)));
        Cancel(order);
        Exercise(FakeSession.Index, Quantity.FromDecimal(1m));
        Roll(null!, new DateOnly(2026, 12, 18));
        Log("done");
        Warn("careful");
    }

    public StrategyInstrument Find(string symbol)
        => InstrumentOf(NjordSymbol.Parse(symbol));

    public StrategyInstrument Find(InstrumentId id)
        => InstrumentOf(id);

    public Sma FollowAverage(InstrumentId instrument, BarPeriod? period = null)
        => Follow(new Sma(2), instrument, period);

    public void FollowTwice(InstrumentId instrument)
        => Follow(FollowAverage(instrument), instrument);

    protected override void OnStarted()
    {
        Events.Add("started");
        AtStart?.Invoke(this);
    }

    protected override void OnStopped()
        => Events.Add("stopped");

    protected override void OnBar(in Bar bar)
    {
        Events.Add("bar");
        AtBar?.Invoke(this);
    }

    protected override void OnQuote(in Quote quote)
        => Events.Add("quote");

    protected override void OnTrade(in Trade trade)
        => Events.Add("trade");

    protected override void OnSessionOpened(MarketSession session)
        => Events.Add("opened");

    protected override void OnSessionClosed(MarketSession session)
        => Events.Add("closed");

    protected override void OnCorporateAction(CorporateAction action)
        => Events.Add("corporate action");

    protected override void OnOrderEvent(in Order order, in OrderEvent orderEvent)
        => Events.Add($"{order.Id} {orderEvent.Kind}");

    protected override void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
        => Events.Add("derivative");
}
