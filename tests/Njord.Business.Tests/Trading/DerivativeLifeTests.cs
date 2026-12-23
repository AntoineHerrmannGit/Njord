using Njord.Domain.Calendars;
using Njord.Domain.Chains;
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
/// Futures and options end as they do on the market: paid every day, rolled, exercised or assigned (BT-05).
/// </summary>
public sealed class DerivativeLifeTests
{
    private static readonly DateOnly _expiry = new(2027, 3, 19);
    private static readonly InstrumentId _apple = new(1);
    private static readonly InstrumentId _appleCall = new(2);
    private static readonly InstrumentId _applePut = new(3);
    private static readonly InstrumentId _march = new(4);
    private static readonly InstrumentId _june = new(5);
    private static readonly InstrumentId _marchCall = new(6);
    private static readonly Currency _dollar = new("USD");
    private static readonly TradingCalendar _calendar = new(
        "TEST", "America/New_York", WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(9, 30), new TimeOnly(16, 0))), []);

    private readonly ReplayClock _clock = new(Timestamp.FromDateTime(new DateTime(2027, 3, 15, 15, 0, 0, DateTimeKind.Utc)));
    private readonly DerivativeJournal _journal = new();
    private readonly Instrument _marchContract;
    private readonly Instrument _juneContract;
    private readonly TradableUniverse _universe;
    private readonly TradingPortfolio _portfolio;
    private readonly OrderManager _orders;
    private readonly DerivativeProcessor _derivatives;

    public DerivativeLifeTests()
    {
        // Given an investor with 100,000 dollars, the week of the expiry of March
        _marchContract = Define(_march, "E-mini S&P 500 March", 50m, new FutureTerms("ES", new ContractMonth(2027, 3), _expiry, SettlementMethod.Cash, null));
        _juneContract = Define(_june, "E-mini S&P 500 June", 50m, new FutureTerms("ES", new ContractMonth(2027, 6), new DateOnly(2027, 6, 18), SettlementMethod.Cash, null));
        Instrument[] instruments =
        [
            Define(_apple, "Apple", 1m, new EquityTerms(EquityKind.CommonStock)),
            Define(_appleCall, "Apple call 260", 100m, OptionOn(_apple, OptionRight.Call, 260m)),
            Define(_applePut, "Apple put 240", 100m, OptionOn(_apple, OptionRight.Put, 240m)),
            _marchContract,
            _juneContract,
            Define(_marchCall, "Call 6000 on March", 50m, OptionOn(_march, OptionRight.Call, 6_000m)),
        ];
        _universe = TradableUniverse.Build(instruments, new DateOnly(2027, 3, 15), _expiry);
        Assert.Empty(_universe.Rejections);
        _portfolio = new TradingPortfolio(_universe.Specs, CurrencyTable.Iso4217, new Money(100_000m, _dollar));
        _orders = new OrderManager(_clock, new OrderChecker(_universe.Specs, _universe.TickTables, _universe.Sessions), _portfolio);
        _derivatives = new DerivativeProcessor(_portfolio, _orders, instruments, _journal, new DerivativeSettings());
    }

    [Theory]
    [InlineData(230, 98_300)] // The put protects below 240: 1,000 lost on the share, 700 paid for the hedge.
    [InlineData(250, 99_300)] // Only the hedge is lost.
    [InlineData(300, 100_300)] // The call sold caps the gain at 260.
    public void Collar_keeps_the_investor_between_its_two_strikes(decimal appleAtExpiry, decimal expectedValue)
    {
        // Given 100 Apple at 250, a put bought at 240 and a call sold at 260
        Trade(OrderSide.Buy, _apple, 100m, 250m);
        Trade(OrderSide.Buy, _applePut, 1m, 10m);
        Trade(OrderSide.Sell, _appleCall, 1m, 3m);

        // When both options expire
        Mark(_apple, appleAtExpiry);
        _derivatives.Expire(_applePut);
        _derivatives.Expire(_appleCall);

        // Then the investor has what the two strikes promised, and the shares are gone when one was reached
        Assert.Equal(expectedValue, Total());
        Assert.Equal(appleAtExpiry == 250m, _portfolio.PositionOn(_apple).IsOpen);
        Assert.False(_portfolio.PositionOn(_applePut).IsOpen);
        Assert.False(_portfolio.PositionOn(_appleCall).IsOpen);
    }

    [Fact]
    public void Future_held_for_months_is_paid_each_day_and_rolled_before_its_expiry()
    {
        // Given a long future bought on Monday, that a strategy rolls two trading days before its expiry
        var rule = new DaysBeforeExpiryRoll(2, _calendar);
        var schedule = RollSchedule.Build(
            new FutureChain([_marchContract, _juneContract]), MonthCycle.Quarterly, rule, ContractActivityTable.Empty, new DateOnly(2027, 3, 15));
        var roller = new FutureRoller(_portfolio, _orders, schedule);
        Trade(OrderSide.Buy, _march, 1m, 6_000m);

        // When it gains 20 points on Monday and loses 30 on Tuesday
        CloseDayAt(6_020m);
        Assert.Contains(new Money(101_000m, _dollar), _portfolio.Cash);
        CloseDayAt(5_990m);
        Assert.Contains(new Money(99_500m, _dollar), _portfolio.Cash);

        // And it is rolled on Wednesday, June being 60 points higher than March
        var firstRollOrder = _orders.Count + 1;
        roller.RollOn(new DateOnly(2027, 3, 17));
        Fill(firstRollOrder, 5_990m);
        Fill(firstRollOrder + 1, 6_050m);

        // Then the gap between the two contracts is no gain, and the expiry of March changes nothing
        _derivatives.Expire(_march);
        Assert.Equal(99_500m, Total());
        Assert.True(_portfolio.PositionOn(_june).IsOpen);
        Assert.Empty(_journal.Kinds);
    }

    [Fact]
    public void Option_on_a_future_gives_the_future_which_then_ends_in_cash()
    {
        // Given a call on March at 6,000, bought for 15 points
        Trade(OrderSide.Buy, _marchCall, 1m, 15m);

        // When both expire the same day, March being at 6,040
        Mark(_march, 6_040m);
        _derivatives.Expire(_marchCall);
        _derivatives.Expire(_march);

        // Then the investor earns 40 points less the 15 paid, in cash
        Assert.Equal([DerivativeEventKind.Exercised, DerivativeEventKind.SettledInCash], _journal.Kinds);
        Assert.Contains(new Money(101_250m, _dollar), _portfolio.Cash);
        Assert.Equal(101_250m, Total());
    }

    private static OptionTerms OptionOn(InstrumentId underlying, OptionRight right, decimal strike)
        => new(underlying, right, Price.FromDecimal(strike), ExerciseStyle.American, _expiry, SettlementMethod.Physical);

    private static Instrument Define(InstrumentId id, string name, decimal multiplier, InstrumentTerms terms)
        => new(
            id, name, new Venue("XNYS"), _dollar, QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch),
            new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), multiplier, _calendar), terms);

    private void CloseDayAt(decimal marchPrice)
    {
        Mark(_march, marchPrice);
        Assert.True(_universe.Specs.TryGetSlot(_march, out var slot));
        _portfolio.SettleFutures(_universe.Specs[slot].Calendar);
    }

    private void Mark(InstrumentId instrument, decimal price)
        => _portfolio.Mark(instrument, Price.FromDecimal(price));

    private void Trade(OrderSide side, InstrumentId instrument, decimal quantity, decimal price)
    {
        var id = _orders.Submit(OrderRequest.Market(instrument, side, Quantity.FromDecimal(quantity), TimeInForce.Day));
        _orders.Accept(id);
        _orders.Fill(id, Quantity.FromDecimal(quantity), Price.FromDecimal(price), fees: 0m);
    }

    private void Fill(int order, decimal price)
    {
        var id = new OrderId(order);
        _orders.Accept(id);
        _orders.Fill(id, Quantity.FromDecimal(1m), Price.FromDecimal(price), fees: 0m);
    }

    private decimal Total()
    {
        var valuation = _portfolio.Value();
        Assert.True(valuation.IsComplete);
        return valuation.Total.Amount;
    }
}
