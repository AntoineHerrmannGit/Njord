using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;
using Njord.Execution.Simulation;
using Njord.Execution.Tests.Orders;
using static Njord.Execution.Tests.Orders.OrderSamples;

namespace Njord.Execution.Tests.Simulation;

/// <summary>A simulated venue for the share of the samples, its orders, and market data given in short.</summary>
internal sealed class VenueFixture
{
    private readonly ReplayClock _clock = new(At(21, 15));

    public VenueFixture(MarketDataType executionData, FillSettings? settings = null, TimeSpanNs delay = default)
    {
        Orders = new OrderManager(_clock, Checker(), Recorder);
        var data = new Dictionary<InstrumentId, MarketDataType> { [Share] = executionData, [Future] = executionData };
        var commissions = new Dictionary<InstrumentId, CommissionSchedule> { [Share] = new() { PerUnit = 0.01m }, [Future] = CommissionSchedule.Free };
        Venue = new SimulatedVenue(
            Orders, Specs, Sessions, new StandardFillModel(Ticks, settings ?? new FillSettings { SlippageTicks = 0 }), new CommissionModel(commissions), new VenueSettings(data, delay));
    }

    public OrderRecorder Recorder { get; } = new();

    public OrderManager Orders { get; }

    public SimulatedVenue Venue { get; }

    /// <summary>The fills so far, as <c>order quantity@price</c>.</summary>
    public IEnumerable<string> Fills
        => Recorder.Events
            .Where(orderEvent => orderEvent.Kind == OrderEventKind.Filled)
            .Select(orderEvent => $"{orderEvent.Order.Value} {orderEvent.Quantity}@{orderEvent.Price}");

    public void MoveTo(Timestamp time)
        => Assert.True(_clock.TryAdvanceTo(time));

    /// <summary>A bar of <paramref name="period"/> known at its end.</summary>
    public void Bar(BarPeriod period, Timestamp start, decimal open, decimal high, decimal low, decimal close, decimal volume = 1_000m)
    {
        var bar = new Bar(Share, period, start, Dollars(open), Dollars(high), Dollars(low), Dollars(close), Units(volume));
        MoveTo(bar.End);
        Venue.OnBar(in bar);
    }

    /// <summary>The minute bar that starts at 15:<paramref name="minute"/> on the 21st.</summary>
    public void Minute(int minute, decimal open, decimal high, decimal low, decimal close, decimal volume = 1_000m)
        => Bar(BarPeriod.OneMinute, At(21, 15, minute), open, high, low, close, volume);

    public void Trade(Timestamp time, decimal price, decimal size = 100m)
    {
        MoveTo(time);
        Venue.OnTrade(new Trade(Share, time, time, Dollars(price), Units(size)));
    }

    public void Quote(Timestamp time, decimal? bid, decimal? ask, decimal size = 100m)
    {
        MoveTo(time);
        Venue.OnQuote(new Quote(Share, time, time, PriceOf(bid), Units(bid is null ? 0m : size), PriceOf(ask), Units(ask is null ? 0m : size)));
    }

    public void CloseSession(int day)
    {
        MoveTo(At(day, 21));
        Venue.OnSessionClosed(new TradingCalendarId(0), At(day, 21));
    }

    public OrderId Market(OrderSide side, decimal quantity = 100m, TimeInForce validity = TimeInForce.Day)
        => Orders.Submit(OrderRequest.Market(Share, side, Units(quantity), validity));

    public OrderId Limit(OrderSide side, decimal price, decimal quantity = 100m, TimeInForce validity = TimeInForce.Day)
        => Orders.Submit(OrderRequest.Limit(Share, side, Units(quantity), Dollars(price), validity));

    public OrderId Stop(OrderSide side, decimal price, decimal quantity = 100m)
        => Orders.Submit(OrderRequest.Stop(Share, side, Units(quantity), Dollars(price), TimeInForce.Day));

    public OrderId StopLimit(OrderSide side, decimal stop, decimal limit)
        => Orders.Submit(OrderRequest.StopLimit(Share, side, Units(100m), Dollars(stop), Dollars(limit), TimeInForce.Day));

    private static Price PriceOf(decimal? price)
        => price is null ? Price.Undefined : Dollars(price.Value);
}
