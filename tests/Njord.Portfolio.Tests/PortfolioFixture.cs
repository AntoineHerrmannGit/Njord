using Njord.Domain.Calendars;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Portfolio.Tests;

/// <summary>A portfolio of 100,000 dollars, and orders filled as soon as they are asked for.</summary>
internal sealed class PortfolioFixture
{
    public static readonly InstrumentId Share = new(1);
    public static readonly InstrumentId Future = new(2);
    public static readonly InstrumentId Option = new(3);
    public static readonly InstrumentId EurUsd = new(4);
    public static readonly InstrumentId London = new(5);
    public static readonly InstrumentId Daughter = new(6);
    public static readonly Currency Usd = new("USD");
    public static readonly Currency Eur = new("EUR");
    public static readonly Currency Gbp = new("GBP");
    public static readonly Timestamp Now = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc));

    public PortfolioFixture()
    {
        var specs = new InstrumentSpecTable([
            Spec(Share, AssetClass.Equity, Usd),
            Spec(Future, AssetClass.Future, Usd, 50m),
            Spec(Option, AssetClass.Option, Usd, 100m),
            Spec(EurUsd, AssetClass.Fx, Usd),
            Spec(London, AssetClass.Equity, new Currency("GBX")),
            Spec(Daughter, AssetClass.Equity, Usd)]);
        Portfolio = new TradingPortfolio(specs, CurrencyTable.Iso4217, new Money(100_000m, Usd));
        var ticks = new TickTableSet([TickTable.Constant(new TickSize(Price.FromDecimal(0.0001m)))]);
        Orders = new OrderManager(new ReplayClock(Now), new OrderChecker(specs, ticks, TradingSessionSet.Empty), Portfolio);
    }

    public TradingPortfolio Portfolio { get; }

    public OrderManager Orders { get; }

    public decimal Total
    {
        get
        {
            var valuation = Portfolio.Value();
            Assert.True(valuation.IsComplete);
            return valuation.Total.Amount;
        }
    }

    public void Buy(InstrumentId instrument, decimal quantity, decimal price, decimal fees = 0m)
        => Trade(OrderSide.Buy, instrument, quantity, price, fees);

    public void Sell(InstrumentId instrument, decimal quantity, decimal price, decimal fees = 0m)
        => Trade(OrderSide.Sell, instrument, quantity, price, fees);

    public void Mark(InstrumentId instrument, decimal price)
        => Portfolio.Mark(instrument, Price.FromDecimal(price));

    public decimal CashIn(Currency currency)
        => Portfolio.Cash.SingleOrDefault(money => money.Currency == currency, Money.Zero(currency)).Amount;

    private static InstrumentSpec Spec(InstrumentId id, AssetClass assetClass, Currency currency, decimal multiplier = 1m)
    {
        Assert.True(Multiplier.TryFromDecimal(multiplier, out var pointValue));
        var isFx = assetClass == AssetClass.Fx;
        return new InstrumentSpec(
            id, new Venue("XNYS"), currency, assetClass, QuoteConvention.Price, new TickTableId(0), TradingCalendarId.Continuous,
            Quantity.FromDecimal(1m), pointValue, Timestamp.MaxValue, InstrumentId.None, Price.Undefined, OptionRight.None, ExerciseStyle.None,
            isFx ? Eur : Currency.None, isFx ? Usd : Currency.None);
    }

    private void Trade(OrderSide side, InstrumentId instrument, decimal quantity, decimal price, decimal fees)
    {
        var size = Quantity.FromDecimal(quantity);
        var id = Orders.Submit(OrderRequest.Market(instrument, side, size, TimeInForce.GoodTillCancelled));
        Orders.Accept(id);
        Orders.Fill(id, size, Price.FromDecimal(price), fees);
    }
}
