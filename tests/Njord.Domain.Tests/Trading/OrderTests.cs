using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Domain.Tests.Trading;

public sealed class OrderTests
{
    private static readonly OrderId _id = new(1);
    private static readonly InstrumentId _apple = new(7);

    [Fact]
    public void Order_filled_in_two_parts_has_their_average_price()
    {
        var working = Working(OrderRequest.Limit(_apple, OrderSide.Buy, Lots(300), Dollars(10m), TimeInForce.Day));

        var partly = working.After(OrderEvent.Filled(_id, At(3), Lots(100), Dollars(9m), 1m));
        var filled = partly.After(OrderEvent.Filled(_id, At(4), Lots(200), Dollars(10m), 1m));

        Assert.Equal((OrderStatus.Working, Lots(200), Dollars(9m)), (partly.Status, partly.RemainingQuantity, partly.AverageFillPrice));
        Assert.Equal((OrderStatus.Filled, Quantity.Zero, new Price(9_666_666_666)), (filled.Status, filled.RemainingQuantity, filled.AverageFillPrice));
        Assert.False(filled.IsOpen);
        Assert.Equal(2m, filled.Fees);
        Assert.Equal(Price.Undefined, working.AverageFillPrice);
    }

    [Fact]
    public void Stop_can_be_filled_only_once_triggered()
    {
        var waiting = Working(OrderRequest.Stop(_apple, OrderSide.Sell, Lots(100), Dollars(8m), TimeInForce.Day));
        var fill = OrderEvent.Filled(_id, At(4), Lots(100), Dollars(7.9m), 1m);

        Assert.False(waiting.IsFillable);
        Assert.Throws<InvalidOperationException>(() => waiting.After(in fill));
        Assert.Equal(OrderStatus.Filled, waiting.After(OrderEvent.Triggered(_id, At(3))).After(in fill).Status);
    }

    [Fact]
    public void Same_events_give_the_same_order()
    {
        var request = OrderRequest.Limit(_apple, OrderSide.Buy, Lots(300), Dollars(10m), TimeInForce.GoodTillCancelled);
        OrderEvent[] events =
        [
            OrderEvent.Accepted(_id, At(2)),
            OrderEvent.Filled(_id, At(3), Lots(100), Dollars(10m), 1m),
            OrderEvent.Amended(_id, At(4), request.WithLimitPrice(Dollars(11m))),
            OrderEvent.Cancelled(_id, At(5)),
        ];

        var first = events.Aggregate(Submitted(request), (order, next) => order.After(in next));
        var second = events.Aggregate(Submitted(request), (order, next) => order.After(in next));

        Assert.Equal(first, second);
        Assert.Equal((OrderStatus.Cancelled, Lots(100), Dollars(11m), At(5)), (first.Status, first.FilledQuantity, first.Request.LimitPrice, first.UpdatedAt));
        Assert.Equal(At(4), first.TermsSince);
    }

    [Fact]
    public void Event_that_cannot_follow_is_a_bug()
    {
        var submitted = Submitted(OrderRequest.Market(_apple, OrderSide.Buy, Lots(100), TimeInForce.Day));
        var working = submitted.After(OrderEvent.Accepted(_id, At(2)));
        var cancelled = working.After(OrderEvent.Cancelled(_id, At(3)));

        AssertRefused(submitted, OrderEvent.Filled(_id, At(3), Lots(100), Dollars(1m), 1m));
        AssertRefused(submitted, OrderEvent.Submitted(_id, At(3), submitted.Request, At(9)));
        AssertRefused(working, OrderEvent.Accepted(_id, At(3)));
        AssertRefused(working, OrderEvent.Triggered(_id, At(3)));
        AssertRefused(working, OrderEvent.Filled(_id, At(3), Lots(101), Dollars(1m), 1m));
        AssertRefused(working, OrderEvent.Filled(_id, At(3), Lots(100), Price.Undefined, 1m));
        AssertRefused(working, OrderEvent.Cancelled(_id, At(1)));
        AssertRefused(working, OrderEvent.Cancelled(new OrderId(2), At(3)));
        AssertRefused(cancelled, OrderEvent.Filled(_id, At(4), Lots(100), Dollars(1m), 1m));
        AssertRefused(cancelled, OrderEvent.Expired(_id, At(4)));
        Assert.Throws<ArgumentException>(() => Order.From(OrderEvent.Accepted(_id, At(1))));
    }

    private static void AssertRefused(Order order, OrderEvent next)
        => Assert.Throws<InvalidOperationException>(() => order.After(in next));

    private static Order Submitted(OrderRequest request)
        => Order.From(OrderEvent.Submitted(_id, At(1), in request, At(100)));

    private static Order Working(OrderRequest request)
        => Submitted(request).After(OrderEvent.Accepted(_id, At(2)));

    private static Quantity Lots(decimal quantity)
        => Quantity.FromDecimal(quantity);

    private static Price Dollars(decimal price)
        => Price.FromDecimal(price);

    private static Timestamp At(long second)
        => new(second * 1_000_000_000);
}
