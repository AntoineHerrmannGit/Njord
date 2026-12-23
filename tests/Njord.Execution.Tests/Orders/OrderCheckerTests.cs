using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;
using static Njord.Execution.Tests.Orders.OrderSamples;

namespace Njord.Execution.Tests.Orders;

public sealed class OrderCheckerTests
{
    private static readonly Timestamp _duringSession = At(21, 15);
    private readonly OrderChecker _checker = Checker();

    [Fact]
    public void Terms_a_venue_cannot_take_are_refused()
    {
        AssertReason(OrderRejectionReason.None, Limit(Share, 20m, 10.01m));
        AssertReason(OrderRejectionReason.UnknownInstrument, Limit(new InstrumentId(4), 20m, 10m));
        AssertReason(OrderRejectionReason.UnknownInstrument, default);
        AssertReason(OrderRejectionReason.QuantityNotPositive, Limit(Share, 0m, 10m));
        AssertReason(OrderRejectionReason.QuantityNotPositive, Limit(Share, -20m, 10m));
        AssertReason(OrderRejectionReason.QuantityOffLot, Limit(Share, 25m, 10m));
        AssertReason(OrderRejectionReason.PriceOffTick, Limit(Share, 20m, 10.005m));
        AssertReason(OrderRejectionReason.PriceOffTick, OrderRequest.StopLimit(Share, OrderSide.Buy, Units(20), Dollars(10.005m), Dollars(11m), TimeInForce.Day));
        AssertReason(OrderRejectionReason.PricesDoNotFitType, OrderRequest.Limit(Share, OrderSide.Buy, Units(20), Price.Undefined, TimeInForce.Day));
        AssertReason(OrderRejectionReason.PricesDoNotFitType, Market(TimeInForce.Day).WithLimitPrice(Dollars(10m)));
        AssertReason(OrderRejectionReason.StopCannotBeImmediate, OrderRequest.Stop(Share, OrderSide.Buy, Units(20), Dollars(10m), TimeInForce.FillOrKill));
    }

    [Fact]
    public void Only_immediate_orders_need_an_open_market()
    {
        var evening = At(21, 23);

        Assert.Equal(OrderRejectionReason.None, _checker.Check(Market(TimeInForce.Day), evening));
        Assert.Equal(OrderRejectionReason.MarketClosed, _checker.Check(Market(TimeInForce.ImmediateOrCancel), evening));
        Assert.Equal(OrderRejectionReason.None, _checker.Check(Market(TimeInForce.ImmediateOrCancel), _duringSession));
    }

    [Fact]
    public void Expired_instrument_takes_no_order()
        => Assert.Equal(OrderRejectionReason.InstrumentNoLongerTrades, _checker.Check(Limit(Future, 1m, 10m), At(22, 18)));

    [Fact]
    public void Day_order_ends_with_the_trading_day_it_can_trade_in()
    {
        Assert.Equal(At(21, 21), _checker.ExpiryOf(Market(TimeInForce.Day), _duringSession));
        Assert.Equal(At(22, 21), _checker.ExpiryOf(Market(TimeInForce.Day), At(21, 21)));
        Assert.Equal(Timestamp.MaxValue, _checker.ExpiryOf(Market(TimeInForce.Day), At(23, 21)));
    }

    [Fact]
    public void No_order_outlives_its_instrument()
    {
        var day = Limit(Future, 1m, 10m);
        var untilCancelled = OrderRequest.Market(Future, OrderSide.Buy, Units(1), TimeInForce.GoodTillCancelled);

        Assert.Equal(At(22, 18), _checker.ExpiryOf(in day, At(22, 15)));
        Assert.Equal(At(22, 18), _checker.ExpiryOf(in untilCancelled, _duringSession));
        Assert.Equal(Timestamp.MaxValue, _checker.ExpiryOf(Market(TimeInForce.GoodTillCancelled), _duringSession));
    }

    private static OrderRequest Limit(InstrumentId instrument, decimal quantity, decimal price)
        => OrderRequest.Limit(instrument, OrderSide.Buy, Units(quantity), Dollars(price), TimeInForce.Day);

    private static OrderRequest Market(TimeInForce timeInForce)
        => OrderRequest.Market(Share, OrderSide.Buy, Units(20), timeInForce);

    private void AssertReason(OrderRejectionReason expected, OrderRequest request)
        => Assert.Equal(expected, _checker.Check(in request, _duringSession));
}
