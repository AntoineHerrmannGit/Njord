using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Engine.Instruments;
using Njord.Execution.Orders;
using Njord.Portfolio;
using Njord.Portfolio.Derivatives;

namespace Njord.Business.Tests.Trading;

/// <summary>
/// The value of a portfolio only moves with the markets, the currencies and the costs: never because a share was split,
/// paid its dividend, or was bought in another currency (BT-05, BT-06).
/// </summary>
public sealed class PortfolioLifeTests
{
    private static readonly DateOnly _exDate = new(2026, 12, 22);
    private static readonly InstrumentId _apple = new(1);
    private static readonly InstrumentId _euroDollar = new(2);
    private static readonly InstrumentId _future = new(3);
    private static readonly Currency _euro = new("EUR");
    private static readonly Currency _dollar = new("USD");

    private readonly ReplayClock _clock = new(Timestamp.FromDateTime(new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc)));
    private readonly TradingPortfolio _portfolio;
    private readonly OrderManager _orders;
    private readonly CorporateActionProcessor _corporateActions;

    public PortfolioLifeTests()
    {
        // Given a European investor with 100,000 euros, when a euro is worth 1.25 dollar
        var universe = TradableUniverse.Build([Apple(), EuroDollar(), SmallFuture()], _exDate.AddDays(-1), _exDate);
        Assert.Empty(universe.Rejections);
        _portfolio = new TradingPortfolio(universe.Specs, CurrencyTable.Iso4217, new Money(100_000m, _euro));
        _orders = new OrderManager(_clock, new OrderChecker(universe.Specs, universe.TickTables, universe.Sessions), _portfolio);
        var derivatives = new DerivativeProcessor(_portfolio, _orders, [], new DerivativeJournal(), new DerivativeSettings());
        _corporateActions = new CorporateActionProcessor(_portfolio, _orders, derivatives);
        Mark(_euroDollar, 1.25m);
    }

    [Fact]
    public void Share_bought_abroad_gains_with_its_price_and_with_its_currency()
    {
        // When the investor changes 40,000 euros into dollars, and buys 200 Apple at 250 dollars
        Trade(OrderSide.Sell, _euroDollar, 40_000m, 1.25m);
        Trade(OrderSide.Buy, _apple, 200m, 250m);
        Assert.Equal(100_000m, TotalInEuros());

        // And Apple gains 10%, then the dollar rises to par
        Mark(_apple, 275m);
        var afterApple = TotalInEuros();
        Mark(_euroDollar, 1m);

        // Then the first move earns 4,000 euros, and the second one 11,000 more on the 55,000 dollars held
        Assert.Equal(104_000m, afterApple);
        Assert.Equal(115_000m, TotalInEuros());
    }

    [Theory]
    [InlineData(OrderSide.Buy)]
    [InlineData(OrderSide.Sell)]
    public void Split_and_dividend_leave_the_value_as_it_was(OrderSide side)
    {
        // Given 200 Apple bought, or sold short, at 250 dollars, and a stop order that waits
        Trade(side, _apple, 200m, 250m);
        var stop = _orders.Submit(OrderRequest.Stop(_apple, OrderSide.Sell, Shares(200m), Dollars(240m), TimeInForce.GoodTillCancelled));

        // When Apple is split 5:1, pays 2 dollars per new share, and opens where these two put it: at 48 dollars
        _corporateActions.Process(new Split(_apple, _exDate, _clock.Now, new ShareRatio(5, 1)));
        _corporateActions.Process(new CashDividend(_apple, _exDate, _clock.Now, new Money(2m, _dollar), new DateOnly(2027, 1, 5)));
        Mark(_apple, 48m);

        // Then the investor holds five times more shares, and is neither richer nor poorer, before and after the payment
        Assert.Equal(Shares(1_000m), Quantity.Abs(_portfolio.PositionOn(_apple).Quantity));
        Assert.Equal(100_000m, TotalInEuros());
        _portfolio.PayUntil(new DateOnly(2027, 1, 5));
        Assert.Equal(100_000m, TotalInEuros());

        // And the old stop, which would have sold at once, is gone
        Assert.Equal(OrderStatus.Cancelled, _orders[stop].Status);
    }

    [Fact]
    public void Future_earns_in_dollars_without_any_change_of_currency()
    {
        // When the investor, who has no dollar, buys a future at 6,000 and sells it at 6,025, for 5 dollars a point
        Trade(OrderSide.Buy, _future, 1m, 6_000m);
        Trade(OrderSide.Sell, _future, 1m, 6_025m);

        // Then the 125 dollars gained are in the cash, beside the euros, and worth 100 euros
        Assert.Contains(new Money(125m, _dollar), _portfolio.Cash);
        Assert.Contains(new Money(100_000m, _euro), _portfolio.Cash);
        Assert.Equal(100_100m, TotalInEuros());
    }

    private static Instrument Apple()
        => Define(_apple, "Apple", 0.01m, 1m, new EquityTerms(EquityKind.CommonStock));

    private static Instrument EuroDollar()
        => Define(_euroDollar, "EUR/USD", 0.00001m, 1m, new FxTerms(_euro, _dollar));

    private static Instrument SmallFuture()
        => Define(_future, "Micro S&P 500", 0.25m, 5m, new FutureTerms("MES", new ContractMonth(2027, 3), new DateOnly(2027, 3, 19), SettlementMethod.Cash, null));

    private static Instrument Define(InstrumentId id, string name, decimal tick, decimal multiplier, InstrumentTerms terms)
        => new(
            id, name, new Venue("XNYS"), _dollar, QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch),
            new TradingRules(TickTable.Constant(new TickSize(Dollars(tick))), Shares(1m), multiplier, null), terms);

    private static Quantity Shares(decimal quantity)
        => Quantity.FromDecimal(quantity);

    private static Price Dollars(decimal price)
        => Price.FromDecimal(price);

    private void Mark(InstrumentId instrument, decimal price)
        => _portfolio.Mark(instrument, Dollars(price));

    private void Trade(OrderSide side, InstrumentId instrument, decimal quantity, decimal price)
    {
        var id = _orders.Submit(OrderRequest.Market(instrument, side, Shares(quantity), TimeInForce.Day));
        _orders.Accept(id);
        _orders.Fill(id, Shares(quantity), Dollars(price), fees: 0m);
    }

    private decimal TotalInEuros()
    {
        var valuation = _portfolio.Value();
        Assert.True(valuation.IsComplete);
        return valuation.Total.Amount;
    }
}
