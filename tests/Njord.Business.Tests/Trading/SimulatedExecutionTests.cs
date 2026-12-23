using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Engine.Instruments;
using Njord.Execution.Orders;
using Njord.Execution.Simulation;

namespace Njord.Business.Tests.Trading;

/// <summary>
/// A simulated order gets what the market would have given, or a little less: never a price that was not there, never
/// data that came before it, and always its costs (BT-01, BT-04).
/// </summary>
public sealed class SimulatedExecutionTests
{
    private static readonly DateOnly _day = new(2026, 12, 17);
    private static readonly InstrumentId _apple = new(1);

    private readonly ReplayClock _clock = new(Utc(14, 0));
    private readonly OrderJournal _journal = new();
    private readonly OrderManager _orders;
    private readonly SimulatedVenue _venue;

    public SimulatedExecutionTests()
    {
        var hours = WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(9, 30), new TimeOnly(16, 0)));
        var rules = new TradingRules(TickTable.Constant(new TickSize(Dollars(0.01m))), Shares(1), 1m, new TradingCalendar("NY", "America/New_York", hours, []));
        var apple = new Instrument(
            _apple, "Apple", new Venue("XNAS"), new Currency("USD"), QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch), rules, new EquityTerms(EquityKind.CommonStock));
        var universe = TradableUniverse.Build([apple], _day, _day);
        _orders = new OrderManager(_clock, new OrderChecker(universe.Specs, universe.TickTables, universe.Sessions), _journal);

        // A broker that takes half a cent per share, at least one dollar per order; bars of five minutes fill the orders.
        var commissions = new Dictionary<InstrumentId, CommissionSchedule> { [_apple] = new() { PerUnit = 0.005m, Minimum = 1m } };
        var executionData = new Dictionary<InstrumentId, MarketDataType> { [_apple] = MarketDataType.Bars(new BarPeriod(TimeSpanNs.FromSeconds(300))) };
        _venue = new SimulatedVenue(
            _orders, universe.Specs, universe.Sessions, new StandardFillModel(universe.TickTables, new FillSettings()),
            new CommissionModel(commissions), new VenueSettings(executionData, TimeSpanNs.Zero));
    }

    [Fact]
    public void Order_sent_before_the_opening_is_filled_at_the_first_price_of_the_session()
    {
        // Given an order to buy 100 Apple, sent half an hour before the opening
        var purchase = _orders.Submit(OrderRequest.Market(_apple, OrderSide.Buy, Shares(100), TimeInForce.Day));

        // When Apple trades before the opening, then opens at 251
        Bar(Utc(14, 25), 249m, 249.50m, 248m, 249m);
        Bar(Utc(14, 30), 251m, 252m, 250m, 251.50m);

        // Then it is bought at the opening, one cent worse for the spread, with the minimum commission
        var order = _orders[purchase];
        Assert.Equal((OrderStatus.Filled, Dollars(251.01m), 1m), (order.Status, order.AverageFillPrice, order.Fees));
    }

    [Fact]
    public void Bar_that_reaches_both_the_stop_and_the_target_counts_as_a_loss()
    {
        // Given 1,000 Apple bought around 250, protected by a stop at 248 and with a target at 252
        var target = _orders.Submit(OrderRequest.Limit(_apple, OrderSide.Sell, Shares(1_000), Dollars(252m), TimeInForce.Day));
        var stop = _orders.Submit(OrderRequest.Stop(_apple, OrderSide.Sell, Shares(1_000), Dollars(248m), TimeInForce.Day));

        // When one bar goes from 247.50 to 252.50, and nobody can tell which came first
        Bar(Utc(14, 30), 250m, 252.50m, 247.50m, 251m);

        // Then the stop is filled first, below its price
        var firstFill = _journal.Events.First(orderEvent => orderEvent.Kind == OrderEventKind.Filled);
        Assert.Equal((stop, Dollars(247.99m), 5m), (firstFill.Order, firstFill.Price, firstFill.Fees));

        // And the target is still a live order: a strategy that wants only one of them cancels the other on the fill
        Assert.Equal(OrderStatus.Filled, _orders[target].Status);
    }

    [Fact]
    public void Limit_order_touched_but_not_crossed_is_not_supposed_filled()
    {
        // Given an order to buy at 249
        var purchase = _orders.Submit(OrderRequest.Limit(_apple, OrderSide.Buy, Shares(100), Dollars(249m), TimeInForce.Day));

        // When the market comes down to 249, then to 248.99
        Bar(Utc(14, 30), 250m, 250m, 249m, 250m);
        var afterTouch = _orders[purchase].Status;
        Bar(Utc(14, 35), 250m, 250m, 248.99m, 250m);

        // Then only the second move fills it, at its price
        Assert.Equal(OrderStatus.Working, afterTouch);
        Assert.Equal((OrderStatus.Filled, Dollars(249m)), (_orders[purchase].Status, _orders[purchase].AverageFillPrice));
    }

    private static Quantity Shares(decimal quantity)
        => Quantity.FromDecimal(quantity);

    private static Price Dollars(decimal price)
        => Price.FromDecimal(price);

    private static Timestamp Utc(int hour, int minute)
        => Timestamp.FromDateTime(_day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Utc));

    private void Bar(Timestamp start, decimal open, decimal high, decimal low, decimal close)
    {
        var period = new BarPeriod(TimeSpanNs.FromSeconds(300));
        var bar = new Bar(_apple, period, start, Dollars(open), Dollars(high), Dollars(low), Dollars(close), Shares(10_000));
        Assert.True(_clock.TryAdvanceTo(bar.End));
        _venue.OnBar(in bar);
    }
}
