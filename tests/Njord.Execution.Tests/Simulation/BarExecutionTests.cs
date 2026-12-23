using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Simulation;
using static Njord.Execution.Tests.Orders.OrderSamples;

namespace Njord.Execution.Tests.Simulation;

public sealed class BarExecutionTests
{
    private static readonly MarketDataType _minutes = MarketDataType.Bars(BarPeriod.OneMinute);
    private static readonly MarketDataType _days = MarketDataType.Bars(BarPeriod.OneDay);

    [Fact]
    public void Market_order_is_filled_at_the_next_open_with_slippage_and_commission()
    {
        var market = new VenueFixture(_minutes, new FillSettings { SlippageTicks = 1, SlippageRate = 0.001m });
        var buy = market.Market(OrderSide.Buy);
        market.Market(OrderSide.Sell);

        market.Minute(0, 10m, 11m, 9m, 10.5m);

        Assert.Equal(["1 100@10.02", "2 100@9.98"], market.Fills);
        Assert.Equal(1m, market.Orders[buy].Fees);
    }

    [Fact]
    public void Bar_that_began_before_the_order_arrived_fills_nothing()
    {
        var market = new VenueFixture(_minutes, delay: TimeSpanNs.FromSeconds(1));
        market.Market(OrderSide.Buy);

        market.Minute(0, 10m, 10m, 10m, 10m);
        Assert.Empty(market.Fills);

        market.Minute(1, 11m, 11m, 11m, 11m);
        Assert.Equal(["1 100@11"], market.Fills);
    }

    [Theory]
    [InlineData(LimitFillRule.TradedThrough, 9.50, false)]
    [InlineData(LimitFillRule.TradedThrough, 9.49, true)]
    [InlineData(LimitFillRule.Touched, 9.51, false)]
    [InlineData(LimitFillRule.Touched, 9.50, true)]
    public void Waiting_limit_needs_the_market_to_go_far_enough(LimitFillRule rule, double low, bool isFilled)
    {
        var market = new VenueFixture(_minutes, new FillSettings { LimitRule = rule });
        market.Limit(OrderSide.Buy, 9.50m);
        market.Limit(OrderSide.Sell, 20m - 9.50m);

        market.Minute(0, 10m, 20m - (decimal)low, (decimal)low, 10m);

        Assert.Equal(isFilled ? ["1 100@9.5", "2 100@10.5"] : [], market.Fills);
    }

    [Fact]
    public void Limit_better_than_the_open_takes_it_and_never_pays_more_than_its_price()
    {
        var market = new VenueFixture(_minutes, new FillSettings { SlippageTicks = 5 });
        market.Limit(OrderSide.Buy, 10.03m);
        market.Limit(OrderSide.Buy, 12m);

        market.Minute(0, 10m, 10m, 10m, 10m);

        Assert.Equal(["1 100@10.03", "2 100@10.05"], market.Fills);
    }

    [Fact]
    public void Stop_is_filled_at_its_price_or_at_the_open_beyond_it()
    {
        var market = new VenueFixture(_minutes);
        market.Stop(OrderSide.Sell, 9.50m);
        market.Stop(OrderSide.Sell, 8m);

        market.Minute(0, 10m, 10m, 9.50m, 9.60m);
        market.Minute(1, 7m, 7.5m, 6.5m, 7m);

        Assert.Equal(["1 100@9.5", "2 100@7"], market.Fills);
    }

    [Fact]
    public void Stop_limit_whose_limit_is_jumped_waits_for_a_later_bar()
    {
        var market = new VenueFixture(_minutes);
        var order = market.StopLimit(OrderSide.Buy, stop: 11m, limit: 11.10m);

        market.Minute(0, 12m, 12m, 10m, 12m);
        Assert.True(market.Orders[order].IsTriggered);
        Assert.Empty(market.Fills);

        market.Minute(1, 12m, 12m, 11.05m, 12m);
        Assert.Equal(["1 100@11.1"], market.Fills);
    }

    [Fact]
    public void Stop_comes_before_the_target_reached_in_the_same_bar()
    {
        var market = new VenueFixture(_minutes);
        var target = market.Limit(OrderSide.Sell, 11m);
        var stop = market.Stop(OrderSide.Sell, 9m);
        market.Recorder.Reaction = orderEvent =>
        {
            if (orderEvent.Kind == OrderEventKind.Filled && orderEvent.Order == stop)
            {
                market.Orders.Cancel(target);
            }
        };

        market.Minute(0, 10m, 12m, 8m, 10m);

        Assert.Equal(["2 100@9"], market.Fills);
        Assert.Equal(OrderStatus.Cancelled, market.Orders[target].Status);
    }

    [Fact]
    public void Share_of_the_volume_is_divided_between_the_orders_and_the_rest_waits()
    {
        var market = new VenueFixture(_minutes, new FillSettings { SlippageTicks = 0, MaxVolumeShare = 0.1m });
        market.Market(OrderSide.Buy, 100m);
        market.Market(OrderSide.Buy, 100m);
        market.Market(OrderSide.Sell, 100m);
        var orKilled = market.Market(OrderSide.Sell, 200m, TimeInForce.FillOrKill);

        market.Minute(0, 10m, 10m, 10m, 10m, volume: 1_555m);
        market.Minute(1, 11m, 11m, 11m, 11m, volume: 1_555m);

        Assert.Equal(["1 100@10", "2 50@10", "3 100@10", "2 50@11"], market.Fills);
        Assert.Equal(OrderStatus.Cancelled, market.Orders[orKilled].Status);
    }

    [Fact]
    public void Immediate_order_takes_the_open_or_nothing()
    {
        var market = new VenueFixture(_minutes);
        var patient = market.Limit(OrderSide.Buy, 9.50m, validity: TimeInForce.ImmediateOrCancel);
        market.Limit(OrderSide.Buy, 10.50m, validity: TimeInForce.ImmediateOrCancel);

        market.Minute(0, 10m, 10m, 9m, 10m);

        Assert.Equal(["2 100@10"], market.Fills);
        Assert.Equal(OrderStatus.Cancelled, market.Orders[patient].Status);
    }

    [Fact]
    public void Bar_outside_the_sessions_fills_nothing()
    {
        var market = new VenueFixture(_minutes);
        market.MoveTo(At(21, 21));
        market.Market(OrderSide.Buy);

        market.Bar(BarPeriod.OneMinute, At(22, 14, 29), 10m, 10m, 10m, 10m);
        market.Bar(BarPeriod.OneMinute, At(22, 14, 30), 11m, 11m, 11m, 11m);

        Assert.Equal(["1 100@11"], market.Fills);
    }

    [Fact]
    public void Day_order_meets_the_last_bar_of_the_day_then_expires()
    {
        var market = new VenueFixture(_minutes);
        var filled = market.Limit(OrderSide.Buy, 9m);
        var expired = market.Limit(OrderSide.Buy, 5m);

        market.Bar(BarPeriod.OneMinute, At(21, 20, 59), 10m, 10m, 8m, 8m);
        market.CloseSession(21);

        Assert.Equal(["1 100@9"], market.Fills);
        Assert.Equal((OrderStatus.Filled, OrderStatus.Expired), (market.Orders[filled].Status, market.Orders[expired].Status));
    }

    [Fact]
    public void Day_order_of_a_daily_strategy_waits_for_the_daily_bar_known_after_the_close()
    {
        var market = new VenueFixture(_days);
        market.MoveTo(At(22, 0));
        market.Market(OrderSide.Buy);
        var expired = market.Limit(OrderSide.Buy, 5m);

        market.CloseSession(22);
        Assert.True(market.Orders[expired].IsOpen);

        market.Bar(BarPeriod.OneDay, At(22, 0), 10m, 11m, 9m, 10m);
        Assert.Equal(["1 100@10"], market.Fills);
        Assert.Equal(OrderStatus.Expired, market.Orders[expired].Status);
    }

    [Fact]
    public void Data_not_chosen_for_execution_is_ignored()
    {
        var market = new VenueFixture(_minutes);
        market.Market(OrderSide.Buy);

        market.Trade(At(21, 15, 1), 10m);
        market.Quote(At(21, 15, 1), 10m, 11m);
        market.Bar(BarPeriod.OneHour, At(21, 16), 10m, 10m, 10m, 10m);

        Assert.Empty(market.Fills);
    }

    [Fact]
    public void Order_changed_by_the_strategy_during_a_bar_waits_for_the_next_one()
    {
        var market = new VenueFixture(_minutes);
        var first = market.Market(OrderSide.Buy);
        var second = market.Limit(OrderSide.Buy, 9m);
        market.Recorder.Reaction = orderEvent =>
        {
            if (orderEvent.Kind == OrderEventKind.Filled && orderEvent.Order == first)
            {
                market.Orders.Amend(second, new OrderAmendment(LimitPrice: Dollars(8m)));
            }
        };

        market.Minute(0, 10m, 10m, 7m, 10m);
        market.Minute(1, 10m, 10m, 7m, 10m);

        Assert.Equal(["1 100@10", "2 100@8"], market.Fills);
        Assert.Equal(At(21, 15, 2), market.Recorder.Events[^1].Time);
    }
}
