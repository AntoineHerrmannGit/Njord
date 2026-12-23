using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Engine.Instruments;
using Njord.Execution.Orders;

namespace Njord.Business.Tests.Trading;

/// <summary>
/// A strategy sends orders under the rules of the market, and everything that happens to them is written down, so their
/// state can be told again from the journal (TRD-05, ADR-015).
/// </summary>
public sealed class OrderLifeTests
{
    private static readonly DateOnly _thursday = new(2026, 12, 17);
    private static readonly DateOnly _friday = new(2026, 12, 18);
    private static readonly InstrumentId _apple = new(1);
    private static readonly InstrumentId _corn = new(2);

    private readonly ReplayClock _clock = new(Utc(17, 13, 0));
    private readonly OrderJournal _journal = new();
    private readonly OrderManager _orders;

    public OrderLifeTests()
    {
        var universe = TradableUniverse.Build([Apple(), Corn()], _thursday, _friday);
        _orders = new OrderManager(_clock, new OrderChecker(universe.Specs, universe.TickTables, universe.Sessions), _journal);
    }

    [Fact]
    public void Protected_position_is_told_again_from_the_journal()
    {
        // Given a strategy that bought 100 Apple at the market, and protects them with a stop at 240
        var purchase = _orders.Submit(OrderRequest.Market(_apple, OrderSide.Buy, Shares(100), TimeInForce.Day));
        _orders.Accept(purchase);
        _orders.Fill(purchase, Shares(100), Dollars(250m), 0m);
        var protection = _orders.Submit(OrderRequest.Stop(_apple, OrderSide.Sell, Shares(100), Dollars(240m), TimeInForce.GoodTillCancelled));
        _orders.Accept(protection);

        // When it raises the stop to 248, and the market falls through it
        _orders.Amend(protection, new OrderAmendment(StopPrice: Dollars(248m)));
        _clock.TryAdvanceTo(Utc(18, 15, 0));
        _orders.Trigger(protection);
        _orders.Fill(protection, Shares(100), Dollars(247.90m), 0m);

        // Then the journal alone gives back both orders, as they ended
        Assert.Equal([_orders[purchase], _orders[protection]], Rebuild(_journal.Events));
        Assert.Equal((OrderStatus.Filled, Dollars(247.90m)), (_orders[protection].Status, _orders[protection].AverageFillPrice));
    }

    [Fact]
    public void Day_order_follows_the_trading_day_of_its_market()
    {
        // Given day orders sent on Thursday: on Apple before and after the close, and on corn before its morning pause
        var corn = _orders.Submit(OrderRequest.Limit(_corn, OrderSide.Buy, Shares(1), Dollars(450m), TimeInForce.Day));
        var today = _orders.Submit(OrderRequest.Limit(_apple, OrderSide.Buy, Shares(100), Dollars(240m), TimeInForce.Day));
        _clock.TryAdvanceTo(Utc(17, 22, 0));
        var tomorrow = _orders.Submit(OrderRequest.Limit(_apple, OrderSide.Buy, Shares(100), Dollars(240m), TimeInForce.Day));

        // Then each lasts until the close of the day it can trade in, and the pause of corn ends nothing
        Assert.Equal(Utc(17, 19, 20), _orders[corn].ExpiresAt);
        Assert.Equal(Utc(17, 21, 0), _orders[today].ExpiresAt);
        Assert.Equal(Utc(18, 21, 0), _orders[tomorrow].ExpiresAt);
    }

    [Fact]
    public void Order_the_market_would_refuse_is_rejected_and_the_strategy_goes_on()
    {
        // Given a strategy that computes a price between two cents
        var wrong = _orders.Submit(OrderRequest.Limit(_apple, OrderSide.Buy, Shares(100), Dollars(240.125m), TimeInForce.Day));

        // When it sends the order again on the tick
        var right = _orders.Submit(OrderRequest.Limit(_apple, OrderSide.Buy, Shares(100), Dollars(240.12m), TimeInForce.Day));

        // Then the first order says why it was refused, and the second one is open
        Assert.Equal(OrderRejectionReason.PriceOffTick, _orders[wrong].RejectionReason);
        Assert.True(_orders[right].IsOpen);
    }

    private static List<Order> Rebuild(List<OrderEvent> journal)
        => journal
            .GroupBy(orderEvent => orderEvent.Order)
            .Select(events => events.Skip(1).Aggregate(Order.From(events.First()), (order, next) => order.After(in next)))
            .ToList();

    private static Instrument Apple()
        => new(
            _apple, "Apple", new Venue("XNAS"), new Currency("USD"), QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch),
            Rules(0.01m, new TradingCalendar("NY", "America/New_York", WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(9, 30), new TimeOnly(16, 0))), [])),
            new EquityTerms(EquityKind.CommonStock));

    private static Instrument Corn()
    {
        var hours = new DaySchedule([
            new TradingSession(new TimeOnly(19, 0), new TimeOnly(7, 45), opensPreviousDay: true),
            new TradingSession(new TimeOnly(8, 30), new TimeOnly(13, 20))]);
        return new Instrument(
            _corn, "Corn March 2027", new Venue("XCBT"), new Currency("USD"), QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch),
            Rules(0.25m, new TradingCalendar("GRAINS", "America/Chicago", WeeklySchedule.Weekdays(hours), [])),
            new FutureTerms("ZC", new ContractMonth(2027, 3), new DateOnly(2027, 3, 12), SettlementMethod.Physical, null));
    }

    private static TradingRules Rules(decimal tick, TradingCalendar calendar)
        => new(TickTable.Constant(new TickSize(Dollars(tick))), Shares(1), 1m, calendar);

    private static Quantity Shares(decimal quantity)
        => Quantity.FromDecimal(quantity);

    private static Price Dollars(decimal price)
        => Price.FromDecimal(price);

    private static Timestamp Utc(int day, int hour, int minute)
        => Timestamp.FromDateTime(new DateTime(2026, 12, day, hour, minute, 0, DateTimeKind.Utc));
}
