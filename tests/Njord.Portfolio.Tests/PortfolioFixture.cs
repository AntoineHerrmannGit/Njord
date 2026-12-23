using Njord.Domain.Calendars;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;
using Njord.Portfolio.Derivatives;
using Njord.Portfolio.Tests.Derivatives;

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
    public static readonly InstrumentId Put = new(7);
    public static readonly InstrumentId IndexCall = new(8);
    public static readonly InstrumentId Crude = new(9);
    public static readonly InstrumentId NextFuture = new(10);
    public static readonly InstrumentId StockIndex = new(20);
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
            Spec(Daughter, AssetClass.Equity, Usd),
            Spec(Put, AssetClass.Option, Usd, 100m),
            Spec(IndexCall, AssetClass.Option, Usd, 100m),
            Spec(Crude, AssetClass.Future, Usd, 1_000m),
            Spec(NextFuture, AssetClass.Future, Usd, 50m)]);
        Portfolio = new TradingPortfolio(specs, CurrencyTable.Iso4217, new Money(100_000m, Usd));
        var ticks = new TickTableSet([TickTable.Constant(new TickSize(Price.FromDecimal(0.0001m)))]);
        Orders = new OrderManager(new ReplayClock(Now), new OrderChecker(specs, ticks, TradingSessionSet.Empty), Portfolio);
    }

    public TradingPortfolio Portfolio { get; }

    public OrderManager Orders { get; }

    public DerivativeRecorder Events { get; } = new();

    public decimal Total
    {
        get
        {
            var valuation = Portfolio.Value();
            Assert.True(valuation.IsComplete);
            return valuation.Total.Amount;
        }
    }

    /// <summary>The call and the put on the share have a strike of 10, the one on the index of 6,000.</summary>
    public DerivativeProcessor Derivatives(DerivativeSettings? settings = null)
        => new(
            Portfolio,
            Orders,
            [
                Define(Share, new EquityTerms(EquityKind.CommonStock)),
                Define(Future, FutureOf("ES", SettlementMethod.Cash)),
                Define(Crude, FutureOf("CL", SettlementMethod.Physical)),
                Define(Option, OptionOn(Share, OptionRight.Call, 10m, ExerciseStyle.American, SettlementMethod.Physical)),
                Define(Put, OptionOn(Share, OptionRight.Put, 10m, ExerciseStyle.American, SettlementMethod.Physical)),
                Define(IndexCall, OptionOn(StockIndex, OptionRight.Call, 6_000m, ExerciseStyle.European, SettlementMethod.Cash)),
            ],
            Events,
            settings ?? new DerivativeSettings());

    public static OptionTerms OptionOn(InstrumentId underlying, OptionRight right, decimal strike, ExerciseStyle style, SettlementMethod settlement)
        => new(underlying, right, Price.FromDecimal(strike), style, new DateOnly(2027, 3, 19), settlement);

    public static Instrument Define(InstrumentId id, InstrumentTerms terms)
        => new(id, $"Instrument {id}", new Venue("XNYS"), Usd, QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch), trading: null, terms);

    public void Buy(InstrumentId instrument, decimal quantity, decimal price, decimal fees = 0m)
        => Trade(OrderSide.Buy, instrument, quantity, price, fees);

    public void Sell(InstrumentId instrument, decimal quantity, decimal price, decimal fees = 0m)
        => Trade(OrderSide.Sell, instrument, quantity, price, fees);

    public void Mark(InstrumentId instrument, decimal price)
        => Portfolio.Mark(instrument, Price.FromDecimal(price));

    public decimal CashIn(Currency currency)
        => Portfolio.Cash.SingleOrDefault(money => money.Currency == currency, Money.Zero(currency)).Amount;

    private static FutureTerms FutureOf(string product, SettlementMethod settlement)
        => new(product, new ContractMonth(2027, 3), new DateOnly(2027, 3, 19), settlement, null);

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
