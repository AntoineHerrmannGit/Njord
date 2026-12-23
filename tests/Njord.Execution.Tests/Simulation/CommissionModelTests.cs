using Njord.Domain.Instruments;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Simulation;
using static Njord.Execution.Tests.Orders.OrderSamples;

namespace Njord.Execution.Tests.Simulation;

public sealed class CommissionModelTests
{
    [Fact]
    public void Minimum_is_paid_once_whatever_the_number_of_fills()
    {
        var schedule = new CommissionSchedule { PerUnit = 0.005m, Minimum = 1m };

        Assert.Equal([1m, 0m, 0.5m], FeesOf(schedule, Share, OrderSide.Buy, (100m, 10m), (100m, 10m), (100m, 10m)));
    }

    [Fact]
    public void Parts_of_the_commission_add_up_on_the_value_of_the_contract()
    {
        var schedule = new CommissionSchedule { PerOrder = 2m, PerUnit = 1m, Rate = 0.0001m };

        // 3 contracts at 100 points of 50 dollars are worth 15,000 dollars.
        Assert.Equal([2m + 3m + 1.5m], FeesOf(schedule, Future, OrderSide.Sell, (3m, 100m)));
    }

    [Fact]
    public void Tax_depends_on_the_side_and_comes_on_top_of_the_minimum()
    {
        var british = new CommissionSchedule { Minimum = 3m, PurchaseTaxRate = 0.005m };

        Assert.Equal([3m + 5m], FeesOf(british, Share, OrderSide.Buy, (100m, 10m)));
        Assert.Equal([3m], FeesOf(british, Share, OrderSide.Sell, (100m, 10m)));
    }

    [Fact]
    public void Schedule_is_stated_and_never_negative()
    {
        Assert.Throws<InvalidOperationException>(() => FeesOf(CommissionSchedule.Free, new InstrumentId(9), OrderSide.Buy, (100m, 10m)));
        Assert.Throws<ArgumentException>(() => FeesOf(new CommissionSchedule { Rate = -1m }, Share, OrderSide.Buy, (100m, 10m)));
    }

    private static List<decimal> FeesOf(CommissionSchedule schedule, InstrumentId scheduled, OrderSide side, params (decimal Quantity, decimal Price)[] fills)
    {
        var model = new CommissionModel(new Dictionary<InstrumentId, CommissionSchedule> { [scheduled] = schedule });
        Assert.True(Specs.TryGetSlot(scheduled == Future ? Future : Share, out var slot));
        var id = new OrderId(1);
        var request = OrderRequest.Market(Specs[slot].Id, side, Units(1_000m), TimeInForce.Day);
        var order = Order.From(OrderEvent.Submitted(id, At(21, 15), in request, Timestamp.MaxValue)).After(OrderEvent.Accepted(id, At(21, 15)));
        var fees = new List<decimal>();
        foreach (var (quantity, price) in fills)
        {
            var fee = model.FeesOf(in order, in Specs[slot], Units(quantity), Dollars(price));
            fees.Add(fee);
            order = order.After(OrderEvent.Filled(id, At(21, 15), Units(quantity), Dollars(price), fee));
        }

        return fees;
    }
}
