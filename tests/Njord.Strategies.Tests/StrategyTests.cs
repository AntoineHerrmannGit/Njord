using Njord.Domain.MarketData;
using Njord.Domain.Trading;
using Njord.Strategies.Running;

namespace Njord.Strategies.Tests;

public sealed class StrategyTests
{
    private readonly FakeSession _session = new();

    [Fact]
    public void Orders_have_the_terms_of_their_method_and_last_one_day_by_default()
    {
        Run(strategy => strategy.SendEveryKind(FakeSession.Apple));

        Assert.Equal(
            [
                "order 1: Buy 10 of #1 Day",
                "order 2: Sell 10 of #1 ImmediateOrCancel",
                "order 3: Buy 10 of #1 Day limit 5",
                "order 4: Sell 10 of #1 GoodTillCancelled limit 5",
                "order 5: Buy 10 of #1 Day stop 5",
                "order 6: Sell 10 of #1 Day stop 5",
            ],
            _session.Lines);
    }

    [Theory]
    [InlineData(30, "order 2: Sell 30 of #1 Day")]
    [InlineData(-30, "order 2: Buy 30 of #1 Day")]
    public void Closing_cancels_the_orders_then_trades_the_other_way(int held, string closing)
    {
        _session.Hold(FakeSession.Apple, held);

        Run(strategy =>
        {
            strategy.BuyNow(FakeSession.Apple, 10m);
            Assert.Equal(new OrderId(2), strategy.Close(FakeSession.Apple));
        });

        Assert.Equal(["order 1: Buy 10 of #1 Day", "cancel order 1", closing], _session.Lines);
    }

    [Fact]
    public void Closing_a_flat_position_sends_nothing()
    {
        Run(strategy => Assert.Null(strategy.Close(FakeSession.Apple)));

        Assert.Empty(_session.Lines);
    }

    [Fact]
    public void Other_actions_and_messages_reach_the_session()
    {
        Run(strategy => strategy.ActOtherwise(new OrderId(3)));

        Assert.Equal(
            ["amend order 3", "cancel order 3", "exercise 1 of #2", "roll on 2026-12-18", "Information: done", "Warning: careful"],
            _session.Lines);
    }

    [Fact]
    public void Instruments_are_found_by_symbol_and_by_identity()
    {
        Run(strategy =>
        {
            Assert.Equal(FakeSession.Apple, strategy.Find("EQ:AAPL.US").Id);
            Assert.Equal("EQ:SPY.US", strategy.Find(FakeSession.Index).Symbol.Text);
            Assert.Throws<ArgumentException>(() => strategy.Find("EQ:MSFT.US"));
        });
    }

    [Fact]
    public void Strategy_that_acts_before_its_start_is_told_where_to()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => new ScriptedStrategy().Find("EQ:AAPL.US"));

        Assert.Contains("OnStarted", failure.Message, StringComparison.Ordinal);
    }

    private void Run(Action<ScriptedStrategy> atBar)
    {
        var runner = new StrategyRunner(new ScriptedStrategy { AtBar = atBar }, _session);
        runner.Start();
        runner.Tell(default(Bar));
    }
}
