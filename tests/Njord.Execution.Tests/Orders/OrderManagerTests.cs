using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;
using static Njord.Execution.Tests.Orders.OrderSamples;

namespace Njord.Execution.Tests.Orders;

public sealed class OrderManagerTests
{
    private readonly ReplayClock _clock = new(At(21, 15));
    private readonly OrderRecorder _recorder = new();
    private readonly OrderManager _orders;

    public OrderManagerTests()
        => _orders = new OrderManager(_clock, Checker(), _recorder);

    [Fact]
    public void Listener_hears_every_step_of_an_order()
    {
        var id = _orders.Submit(StopLimit(20m));
        _orders.Accept(id);
        _clock.TryAdvanceTo(At(21, 16));
        _orders.Trigger(id);
        _orders.Fill(id, Units(10), Dollars(10.5m), 0m);
        _orders.Fill(id, Units(10), Dollars(10.5m), 0m);

        Assert.Equal([OrderEventKind.Submitted, OrderEventKind.Accepted, OrderEventKind.Triggered, OrderEventKind.Filled, OrderEventKind.Filled], _recorder.Kinds);
        Assert.Equal((OrderStatus.Filled, At(21, 15), At(21, 16)), (_orders[id].Status, _orders[id].SubmittedAt, _orders[id].UpdatedAt));
        Assert.Empty(OpenOrders());
    }

    [Fact]
    public void Wrong_order_is_rejected_with_its_reason_and_cannot_be_acted_on_meanwhile()
    {
        var cancellation = OrderRejectionReason.None;
        _recorder.Reaction = orderEvent => cancellation = _orders.Cancel(orderEvent.Order);

        var id = _orders.Submit(StopLimit(25m));

        Assert.Equal([OrderEventKind.Submitted, OrderEventKind.Rejected], _recorder.Kinds);
        Assert.Equal((OrderStatus.Rejected, OrderRejectionReason.QuantityOffLot), (_orders[id].Status, _orders[id].RejectionReason));
        Assert.Equal(OrderRejectionReason.OrderIsOver, cancellation);
        Assert.Empty(OpenOrders());
    }

    [Fact]
    public void Amendment_changes_what_it_states_or_says_why_not()
    {
        var id = _orders.Submit(StopLimit(30m));
        _orders.Accept(id);
        Assert.Equal(OrderRejectionReason.None, _orders.Amend(id, new OrderAmendment(StopPrice: Dollars(9m))));
        _orders.Trigger(id);
        _orders.Fill(id, Units(10), Dollars(10m), 0m);

        Assert.Equal(OrderRejectionReason.StopAlreadyTriggered, _orders.Amend(id, new OrderAmendment(StopPrice: Dollars(8m))));
        Assert.Equal(OrderRejectionReason.QuantityAlreadyFilled, _orders.Amend(id, new OrderAmendment(Units(10))));
        Assert.Equal(OrderRejectionReason.PriceOffTick, _orders.Amend(id, new OrderAmendment(LimitPrice: Dollars(1.001m))));
        Assert.Equal(OrderRejectionReason.UnknownOrder, _orders.Amend(new OrderId(2), new OrderAmendment(Units(10))));
        Assert.Equal(OrderRejectionReason.None, _orders.Amend(id, new OrderAmendment(Units(20), Dollars(12m))));

        var request = _orders[id].Request;
        Assert.Equal((Units(20), Dollars(12m), Dollars(9m)), (request.Quantity, request.LimitPrice, request.StopPrice));
    }

    [Fact]
    public void Order_is_cancelled_once()
    {
        var id = _orders.Submit(StopLimit(20m));

        Assert.Equal(OrderRejectionReason.None, _orders.Cancel(id));
        Assert.Equal(OrderRejectionReason.OrderIsOver, _orders.Cancel(id));
        Assert.Equal(OrderRejectionReason.UnknownOrder, _orders.Cancel(new OrderId(0)));
    }

    [Fact]
    public void Orders_expire_when_the_venue_reached_the_end_of_their_validity()
    {
        var today = _orders.Submit(StopLimit(20m));
        var untilCancelled = _orders.Submit(OrderRequest.Market(Share, OrderSide.Buy, Units(20), TimeInForce.GoodTillCancelled));
        _clock.TryAdvanceTo(At(22, 0));

        _orders.ExpireUntil(Share, At(21, 20));
        Assert.Equal([today, untilCancelled], OpenOrders());

        _orders.ExpireUntil(Share, At(21, 21));
        Assert.Equal([untilCancelled], OpenOrders());
        Assert.Equal(OrderStatus.Expired, _orders[today].Status);
    }

    [Fact]
    public void Listener_can_submit_and_cancel_while_orders_expire()
    {
        var first = _orders.Submit(StopLimit(20m));
        var second = _orders.Submit(StopLimit(20m));
        _clock.TryAdvanceTo(At(21, 21));
        _recorder.Reaction = orderEvent =>
        {
            if (orderEvent.Kind == OrderEventKind.Expired)
            {
                _orders.Cancel(second);
                _orders.Submit(StopLimit(20m));
            }
        };

        _orders.ExpireUntil(Share, At(21, 21));

        Assert.Equal((OrderStatus.Expired, OrderStatus.Cancelled), (_orders[first].Status, _orders[second].Status));
        Assert.Equal([new OrderId(3)], OpenOrders());
    }

    private static OrderRequest StopLimit(decimal quantity)
        => OrderRequest.StopLimit(Share, OrderSide.Buy, Units(quantity), Dollars(10m), Dollars(11m), TimeInForce.Day);

    private List<OrderId> OpenOrders()
    {
        var open = new List<OrderId>();
        _orders.CopyOpenOrders(Share, open);
        return open;
    }
}
