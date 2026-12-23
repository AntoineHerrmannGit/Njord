using Njord.Analytics.Indicators;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Strategies.Bricks;
using Njord.Strategies.Bricks.Conditions;
using Njord.Strategies.Bricks.Distances;
using Njord.Strategies.Bricks.Measures;
using Njord.Strategies.Bricks.Sizes;

namespace Njord.Strategies.Tests.Bricks;

public sealed class ComposedStrategyTests
{
    private static Size Ten
        => new FixedQuantity(Quantity.FromDecimal(10m));

    #region Entries and exits

    [Fact]
    public void Position_is_entered_and_left_at_the_next_opening()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(100d)).ExitWhen(CloseBelow(100d)).Trade(Ten));

        session.Play(99m, 101m, 102m, 103m, 98m, 97m);

        Assert.Equal(["Buy 10 at 102", "Sell 10 at 97"], session.Fills);
        Assert.Contains("Information: EQ:AAPL.US: buys 10, IsAbove.", session.Journal);
        Assert.Contains("Information: EQ:AAPL.US: leaves, IsBelow.", session.Journal);
    }

    [Fact]
    public void Opposite_signal_reverses_the_position()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(100d)).SellShortWhen(CloseBelow(100d)).Trade(Ten));

        session.Play(101m, 101m, 99m, 99m, 99m);

        Assert.Equal(["Buy 10 at 101", "Sell 10 at 99", "Sell 10 at 99"], session.Fills);
        Assert.Equal(-10m, session.Held);
    }

    [Fact]
    public void Filters_block_the_entries_and_not_the_exits()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CloseAbove(100d)).OnlyWhen(CloseBelow(105d)).ExitWhen(CloseAbove(110d)).Trade(Ten));

        session.Play(106m, 106m, 104m, 104m, 111m, 111m, 111m);

        Assert.Equal(["Buy 10 at 104", "Sell 10 at 111"], session.Fills);
    }

    [Fact]
    public void Contradictory_signals_do_nothing()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).SellShortWhen(CloseAbove(1d)).Trade(Ten));

        session.Play(10m, 10m);

        Assert.Empty(session.Journal);
    }

    [Fact]
    public void Nothing_is_traded_before_every_indicator_is_ready()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CloseAbove(1d)).OnlyWhen(new NoneOf(new IsAbove(new Sma(3), 1_000d))).Trade(Ten));

        session.Play(10m, 10m);
        Assert.Empty(session.OpenOrders);
        session.Play(10m);

        Assert.Equal(["Buy 10 market"], session.OpenOrders);
    }

    [Fact]
    public void Time_held_and_time_out_are_counted_in_bars()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CloseAbove(1d)).OnlyWhen(new OutFor(3)).ExitWhen(new HeldFor(2)).Trade(Ten));

        // Bought at the opening of bar 1 and held for bars 1 and 2, sold at 3, out for bars 3, 4 and 5, bought at 6.
        session.Play(10m, 11m, 12m, 13m, 14m, 15m, 16m);

        Assert.Equal(["Buy 10 at 11", "Sell 10 at 13", "Buy 10 at 16"], session.Fills);
    }

    [Fact]
    public void Position_held_at_the_start_is_not_bought_again()
    {
        var strategy = new DescribedStrategy(builder => builder.BuyWhen(CloseAbove(1d)).ExitWhen(CloseAbove(11d)).Trade(Ten));
        var session = new BrickSession(strategy, alreadyHeld: 10m);

        session.Play(10m, 10m, 12m, 12m);

        Assert.Equal(["Sell 10 at 12"], session.Fills);
    }

    #endregion

    #region Stops and targets

    [Fact]
    public void Stop_and_target_wait_in_the_market_and_one_cancels_the_other()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CrossesAbove(100d)).Trade(Ten).StopLoss(new PriceFraction(0.05)).TakeProfit(new RiskMultiple(2d)));

        session.Play(99m, 101m, 200m);
        Assert.Equal(["Sell 10 stop 190", "Sell 10 limit 220"], session.OpenOrders);

        // Both are reached in the same bar: the stop goes first, and the target must not sell again.
        session.PlayBar(200m, 230m, 180m, 200m);

        Assert.Equal(["Buy 10 at 200", "Sell 10 at 190"], session.Fills);
        Assert.Empty(session.OpenOrders);
    }

    [Fact]
    public void Short_position_is_protected_the_other_way()
    {
        var session = Trade(strategy => strategy
            .SellShortWhen(CloseAbove(1d)).Trade(Ten).StopLoss(new PriceFraction(0.1)).TrailingStop(new PriceFraction(0.2)).TakeProfit(new PriceFraction(0.5)));

        session.Play(100m, 100m);
        Assert.Equal(["Buy 10 stop 110", "Buy 10 limit 50"], session.OpenOrders);

        // 80 + 20 % = 96 is now closer than 110.
        session.PlayBar(100m, 100m, 80m, 90m);

        Assert.Equal(["Buy 10 stop 96", "Buy 10 limit 50"], session.OpenOrders);
    }

    [Fact]
    public void Trailing_stop_follows_the_best_price_and_never_goes_back()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(Ten).TrailingStop(new PriceFraction(0.1)));

        session.Play(100m, 100m);
        Assert.Equal(["Sell 10 stop 90"], session.OpenOrders);
        session.PlayBar(100m, 120m, 100m, 110m);
        Assert.Equal(["Sell 10 stop 108"], session.OpenOrders);
        session.PlayBar(110m, 112m, 109m, 110m);

        Assert.Equal(["Sell 10 stop 108"], session.OpenOrders);
    }

    [Fact]
    public void Stop_prices_are_rounded_away_from_the_market()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CloseAbove(1d)).Trade(Ten).StopLoss(new PriceFraction(0.0333)).TakeProfit(new PriceFraction(0.0333)));

        // 10.01 ± 0.333333
        session.Play(10.01m, 10.01m);

        Assert.Equal(["Sell 10 stop 9.67", "Sell 10 limit 10.35"], session.OpenOrders);
    }

    [Fact]
    public void Range_gives_the_distance_of_the_stop()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(Ten).StopLoss(new AtrMultiple(2d, new Atr(1))));

        session.PlayBar(100m, 103m, 98m, 100m);
        session.PlayBar(100m, 101m, 100m, 100m);

        // The range was 5 when the order was filled; that of the bar that follows does not move the stop.
        Assert.Equal(["Sell 10 stop 90"], session.OpenOrders);
    }

    [Fact]
    public void Stop_further_than_the_price_is_told_and_not_sent()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(Ten).StopLoss(new PriceFraction(1.5)));

        session.Play(100m, 100m);

        Assert.Empty(session.OpenOrders);
        Assert.Contains("Warning: EQ:AAPL.US: the stop is further than the price itself, there is none.", session.Journal);
    }

    [Fact]
    public void Orders_follow_the_quantity_filled_part_by_part()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CrossesAbove(99d)).Trade(Ten).StopLoss(new PriceFraction(0.1)).TakeProfit(new PriceFraction(0.1)));
        session.Play(98m, 100m);

        session.FillOldest(100m, 4m);
        Assert.Equal(["Buy 6 market", "Sell 4 stop 90", "Sell 4 limit 110"], session.OpenOrders);

        // The average price is 100 + 6 × 10 / 10 = 106.
        session.FillOldest(110m);
        Assert.Equal(["Sell 10 stop 95.4", "Sell 10 limit 116.6"], session.OpenOrders);
    }

    [Fact]
    public void Exit_takes_the_orders_out_of_the_market()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CrossesAbove(99d)).ExitWhen(new HeldFor(1)).Trade(Ten).StopLoss(new PriceFraction(0.1)).TakeProfit(new PriceFraction(0.1)));

        session.Play(98m, 100m, 100m);
        Assert.Equal(["Sell 10 market"], session.OpenOrders);
        session.FillOldest(100m, 4m);
        Assert.Equal(["Sell 6 market"], session.OpenOrders);
        session.FillOldest(100m);

        Assert.Equal(0m, session.Held);
        Assert.Empty(session.OpenOrders);
    }

    #endregion

    #region Sizes

    [Fact]
    public void Size_is_a_part_of_the_capital_in_whole_lots()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(new CapitalFraction(0.5)));

        session.Play(300m);

        Assert.Equal(["Buy 16 market"], session.OpenOrders);
    }

    [Fact]
    public void Size_follows_the_risk_up_to_the_largest_position()
    {
        // 1 % of 10 000 is 100; each share loses 10.
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(new RiskFraction(0.01)).StopLoss(new PriceFraction(0.1)));
        session.Play(100m);
        Assert.Equal(["Buy 10 market"], session.OpenOrders);

        // Each share loses 0.1: 1 000 shares would be worth ten times the capital.
        var close = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(new RiskFraction(0.01)).StopLoss(new PriceFraction(0.001)));
        close.Play(100m);
        Assert.Equal(["Buy 100 market"], close.OpenOrders);

        var half = Trade(strategy => strategy
            .BuyWhen(CloseAbove(1d)).Trade(new RiskFraction(0.01) { LargestPosition = 0.5 }).StopLoss(new PriceFraction(0.001)));
        half.Play(100m);
        Assert.Equal(["Buy 50 market"], half.OpenOrders);
    }

    [Fact]
    public void Size_that_cannot_be_traded_is_told()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(new CapitalFraction(0.5)));

        session.Play(9_000m);
        session.IsValueUnknown = true;
        session.Play(100m);

        Assert.Equal(
            [
                "Information: EQ:AAPL.US: IsAbove, but the quantity is below one lot.",
                "Warning: EQ:AAPL.US: IsAbove, but the quantity cannot be computed: a price or an exchange rate is missing.",
            ],
            session.Journal);
    }

    [Fact]
    public void Refused_order_is_told_and_tried_again_at_the_next_signal()
    {
        var session = Trade(strategy => strategy.BuyWhen(CloseAbove(1d)).Trade(Ten));
        session.IsRefusing = true;
        session.Play(100m);
        Assert.Contains("Warning: EQ:AAPL.US: the order to Buy 10 (Market) is refused: MarketClosed.", session.Journal);

        session.IsRefusing = false;
        session.Play(100m, 100m);

        Assert.Equal(10m, session.Held);
    }

    #endregion

    #region Corporate actions

    [Fact]
    public void Split_restates_the_stop_the_target_and_the_quantity()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(CrossesAbove(99d)).Trade(Ten).TrailingStop(new PriceFraction(0.1)).TakeProfit(new PriceFraction(0.2)));
        session.Play(98m, 100m, 100m);

        session.Split(4, 1);
        Assert.Equal(["Sell 40 stop 22.5", "Sell 40 limit 30"], session.OpenOrders);
        session.Play(26m);

        Assert.Equal(["Sell 40 stop 23.4", "Sell 40 limit 30"], session.OpenOrders);
        Assert.Equal(["Buy 10 at 100"], session.Fills);
    }

    [Fact]
    public void Split_restates_the_order_that_waits_for_the_opening()
    {
        var session = Trade(strategy => strategy.BuyWhen(CrossesAbove(99d)).Trade(Ten));
        session.Play(98m, 100m);

        session.Split(4, 1);
        Assert.Equal(["Buy 40 market"], session.OpenOrders);

        // One share for a hundred: not even one is left to buy.
        session.Split(1, 100);

        Assert.Empty(session.OpenOrders);
    }

    [Fact]
    public void Event_that_cannot_be_restated_is_told_when_something_is_held()
    {
        var spinOff = new SpinOff(BrickSession.Apple, new DateOnly(2026, 12, 14), Timestamp.UnixEpoch, new InstrumentId(9), new ShareRatio(1, 3));
        var session = Trade(strategy => strategy.BuyWhen(CrossesAbove(99d)).Trade(Ten).StopLoss(new PriceFraction(0.1)));
        session.Play(98m, 100m);
        session.Tell(spinOff);
        Assert.DoesNotContain(session.Journal, line => line.StartsWith("Warning", StringComparison.Ordinal));
        session.Play(100m);

        session.Tell(spinOff);

        Assert.Contains(session.Journal, line => line.Contains("the stop and the target do not take this event into account", StringComparison.Ordinal));
        Assert.Equal(["Sell 10 stop 90"], session.OpenOrders);
    }

    #endregion

    #region Description

    [Fact]
    public void Incomplete_strategy_is_refused_with_everything_wrong()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Trade(strategy => strategy
            .OnlyWhen(CloseAbove(1d)).TakeProfit(new RiskMultiple(2d)).TakeProfit(new PriceFraction(0.1))));

        Assert.Equal(
            "The strategy of EQ:AAPL.US is not complete: it never enters, for lack of BuyWhen or SellShortWhen. Trade does not tell how much. "
            + "a brick measures the risk, and there is no StopLoss nor TrailingStop. "
            + "Trade, StopLoss, TrailingStop and TakeProfit can each be given once only.",
            error.Message);
    }

    [Fact]
    public void Example_of_the_guide_can_be_traded()
    {
        var session = Trade(strategy => strategy
            .BuyWhen(new CrossesAbove(new Sma(20), new Sma(50)))
            .OnlyWhen(new IsAbove(new Adx(), 25))
            .Trade(new RiskFraction(0.01))
            .StopLoss(new AtrMultiple(3))
            .TakeProfit(new RiskMultiple(2))
            .ExitWhen(new HeldFor(60)));

        // A fall, then a rise.
        for (var bar = 0; bar < 120; bar++)
        {
            var close = 100m + Math.Abs(bar - 60);
            session.PlayBar(close, close + 1m, close - 1m, close);
        }

        // A bar moves by 2: the stop is 6 away and the target 12. 1 % of 10 000 is lost with 16 shares, which earn 192.
        Assert.StartsWith("Buy 16", session.Fills.First(), StringComparison.Ordinal);
        Assert.Equal(2, session.Fills.Count());
        Assert.Equal(10_192m, session.TotalValue!.Value.Amount);
    }

    [Fact]
    public void Brick_or_indicator_shared_by_two_instruments_is_refused()
    {
        var average = new Sma(2);
        var condition = CloseAbove(1d);

        Assert.Throws<InvalidOperationException>(() => new BrickSession(
            new DescribedStrategy(strategy => strategy.BuyWhen(new IsAbove(average, 1d)).Trade(Ten)) { IsEveryInstrumentTraded = true }));
        Assert.Throws<InvalidOperationException>(() => new BrickSession(
            new DescribedStrategy(strategy => strategy.BuyWhen(condition).Trade(Ten)) { IsEveryInstrumentTraded = true }));
    }

    [Fact]
    public void Each_instrument_is_traded_with_its_own_bricks()
    {
        var session = new BrickSession(
            new DescribedStrategy(strategy => strategy.BuyWhen(CrossesAbove(100d)).Trade(Ten)) { IsEveryInstrumentTraded = true });

        session.Play(99m, 101m);
        session.PlayBar(50m, 50m, 50m, 50m, BrickSession.Index);
        session.Play(102m);

        Assert.Equal(["Buy 10 at 102"], session.Fills);
        Assert.Empty(session.OpenOrders);
    }

    [Fact]
    public void Indicator_of_an_index_filters_the_entries_on_a_share()
    {
        Sma index = null!;
        var session = new BrickSession(
            new DescribedStrategy(strategy => strategy.BuyWhen(CloseAbove(1d)).OnlyWhen(new IsAbove(index, 400d)).Trade(Ten))
            {
                AtStart = strategy => index = strategy.FollowIndex(new Sma(1)),
            });

        session.PlayBar(300m, 300m, 300m, 300m, BrickSession.Index);
        session.Play(10m);
        Assert.Empty(session.OpenOrders);
        session.PlayBar(500m, 500m, 500m, 500m, BrickSession.Index);
        session.Play(10m);

        Assert.Equal(["Buy 10 market"], session.OpenOrders);
    }

    [Fact]
    public void Bars_of_two_lengths_must_be_told_apart()
    {
        var minute = new BarPeriod(TimeSpanNs.FromSeconds(60));
        var session = Trade(strategy => strategy.OnBarsOf(minute).BuyWhen(CloseAbove(1d)).Trade(Ten));
        session.Play(10m);
        Assert.Empty(session.OpenOrders);
        session.PlayBar(10m, 10m, 10m, 10m, period: minute);
        Assert.Equal(["Buy 10 market"], session.OpenOrders);

        var ambiguous = Trade(strategy => strategy.BuyWhen(CloseAbove(100d)).Trade(Ten));
        ambiguous.Play(10m);
        Assert.Throws<InvalidOperationException>(() => ambiguous.PlayBar(10m, 10m, 10m, 10m, period: minute));
    }

    [Fact]
    public void Author_can_prepare_a_value_and_trade_beside_the_bricks()
    {
        var isWanted = false;
        var strategy = new DescribedStrategy(builder => builder
            .BuyWhen(new CustomCondition("wanted", _ => isWanted)).Trade(Ten).StopLoss(new PriceFraction(0.1)))
        {
            AtBar = (author, bar) =>
            {
                isWanted = bar.Close == Price.FromDecimal(100m);
                if (bar.Close == Price.FromDecimal(120m))
                {
                    author.BuyMore(10m);
                }
            },
        };
        var session = new BrickSession(strategy);

        session.Play(99m, 100m, 110m, 120m, 130m);

        // 10 at 110 and 10 at 130: the stop is at 10 % of their average, for both.
        Assert.Equal(["Sell 20 stop 108"], session.OpenOrders);
        Assert.Contains("Information: EQ:AAPL.US: buys 10, wanted.", session.Journal);
    }

    [Fact]
    public void Wrong_settings_are_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceFraction(0d));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AtrMultiple(-1d));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiskMultiple(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapitalFraction(0d));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiskFraction(0.01) { LargestPosition = 0d });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedQuantity(Quantity.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeldFor(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OutFor(0));
    }

    #endregion

    private static BrickSession Trade(Action<StrategyBuilder> describe)
        => new(new DescribedStrategy(describe));

    private static IsAbove CloseAbove(double level)
        => new(Measure.Of(BarInput.Close), level);

    private static IsBelow CloseBelow(double level)
        => new(Measure.Of(BarInput.Close), level);

    private static CrossesAbove CrossesAbove(double level)
        => new(Measure.Of(BarInput.Close), level);
}
