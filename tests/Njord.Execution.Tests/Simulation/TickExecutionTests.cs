using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;
using Njord.Execution.Simulation;
using static Njord.Execution.Tests.Orders.OrderSamples;

namespace Njord.Execution.Tests.Simulation;

public sealed class TickExecutionTests
{
    private static readonly FillSettings _shared = new() { SlippageTicks = 1, MaxVolumeShare = 1m };

    [Fact]
    public void Quotes_fill_at_the_price_displayed_and_for_its_size()
    {
        var market = new VenueFixture(MarketDataType.Quotes, _shared);
        market.Market(OrderSide.Buy, 150m);
        market.Market(OrderSide.Sell, 50m);

        market.Quote(At(21, 15), 9m, 10m);
        market.Quote(At(21, 15, 1), 9.90m, 10.10m);
        market.Quote(At(21, 15, 2), 9.80m, null);
        market.Quote(At(21, 15, 3), 9.80m, 10.20m);

        Assert.Equal(["1 100@10.1", "2 50@9.9", "1 50@10.2"], market.Fills);
    }

    [Fact]
    public void Limit_takes_the_quote_when_it_arrives_and_gives_its_own_price_when_it_waits()
    {
        var market = new VenueFixture(MarketDataType.Quotes, _shared);
        market.Limit(OrderSide.Buy, 10.50m);
        market.Limit(OrderSide.Buy, 9.50m);

        market.Quote(At(21, 15, 1), 9.90m, 10m, 1_000m);
        market.Quote(At(21, 15, 2), 9.30m, 9.40m, 1_000m);

        Assert.Equal(["1 100@10", "2 100@9.5"], market.Fills);
    }

    [Fact]
    public void Stops_watch_the_side_they_would_trade_with()
    {
        var market = new VenueFixture(MarketDataType.Quotes, _shared);
        var stop = market.Stop(OrderSide.Sell, 9.50m);
        var stopLimit = market.StopLimit(OrderSide.Buy, stop: 10.50m, limit: 10.55m);

        market.Quote(At(21, 15, 1), 9.51m, 10.49m);
        Assert.False(market.Orders[stop].IsTriggered || market.Orders[stopLimit].IsTriggered);

        market.Quote(At(21, 15, 2), 9.40m, 10.60m);
        Assert.Equal(["1 100@9.4"], market.Fills);
        Assert.True(market.Orders[stopLimit].IsTriggered);

        market.Quote(At(21, 15, 3), 9.40m, 10.52m);
        Assert.Equal(["1 100@9.4", "2 100@10.55"], market.Fills);
    }

    [Fact]
    public void Trades_fill_arriving_orders_at_their_price_and_waiting_ones_when_traded_through()
    {
        var market = new VenueFixture(MarketDataType.Trades, _shared);
        market.Market(OrderSide.Buy);
        market.Limit(OrderSide.Buy, 9.50m);

        market.Trade(At(21, 15, 1), 10m);
        market.Trade(At(21, 15, 2), 9.50m);
        Assert.Equal(["1 100@10.01"], market.Fills);

        market.Trade(At(21, 15, 3), 9.40m, size: 45m);
        Assert.Equal(["1 100@10.01", "2 40@9.5"], market.Fills);
    }

    [Fact]
    public void Trade_after_the_close_expires_day_orders_without_filling_them()
    {
        var market = new VenueFixture(MarketDataType.Trades);
        var day = market.Market(OrderSide.Buy);
        market.Market(OrderSide.Buy, validity: TimeInForce.GoodTillCancelled);

        market.Trade(At(21, 21), 10m);
        Assert.Empty(market.Fills);
        Assert.Equal(OrderStatus.Expired, market.Orders[day].Status);

        market.Trade(At(22, 14, 30), 10m);
        Assert.Equal(["2 100@10"], market.Fills);
    }

    [Fact]
    public void Venue_refuses_settings_that_would_leave_orders_without_answer()
    {
        var orders = new OrderManager(new ReplayClock(At(21, 15)), Checker(), new Tests.Orders.OrderRecorder());
        var fills = new StandardFillModel(Ticks, new FillSettings());
        var costs = new CommissionModel(new Dictionary<InstrumentId, CommissionSchedule>());
        var onlyShare = new Dictionary<InstrumentId, MarketDataType> { [Share] = MarketDataType.Trades };

        Assert.Throws<ArgumentException>(() => new SimulatedVenue(orders, Specs, Sessions, fills, costs, new VenueSettings(onlyShare, TimeSpanNs.Zero)));
        Assert.Throws<ArgumentException>(() => new SimulatedVenue(orders, Specs, Sessions, fills, costs, new VenueSettings(onlyShare, TimeSpanNs.FromSeconds(-1))));
        Assert.Throws<ArgumentException>(() => new StandardFillModel(Ticks, new FillSettings { SlippageTicks = -1 }));
        Assert.Throws<ArgumentException>(() => new StandardFillModel(Ticks, new FillSettings { MaxVolumeShare = 0m }));
    }
}
