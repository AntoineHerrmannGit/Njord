using Njord.Domain.Calendars;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Strategies.Running;

namespace Njord.Strategies.Tests.Running;

public sealed class StrategyRunnerTests
{
    private readonly FakeSession _session = new();

    [Fact]
    public void Every_event_reaches_its_method()
    {
        var strategy = new ScriptedStrategy();
        var runner = new StrategyRunner(strategy, _session);
        var hours = new MarketSession([], new SessionWindow(Timestamp.UnixEpoch, Timestamp.MaxValue));
        var submission = OrderEvent.Submitted(new OrderId(7), Timestamp.UnixEpoch, default, Timestamp.MaxValue);

        runner.Start();
        runner.TellOpening(hours);
        runner.Tell(default(Bar));
        runner.Tell(default(Quote));
        runner.Tell(default(Trade));
        runner.Tell(null!);
        runner.Tell(Order.From(in submission), in submission);
        runner.Tell(default(DerivativeEvent));
        runner.TellClosing(hours);
        runner.Stop();
        runner.Stop();

        Assert.Equal(
            ["started", "opened", "bar", "quote", "trade", "corporate action", "order 7 Submitted", "derivative", "closed", "stopped"],
            strategy.Events);
    }

    [Fact]
    public void Strategy_runs_once_and_only_between_its_start_and_its_stop()
    {
        var strategy = new ScriptedStrategy();
        var runner = new StrategyRunner(strategy, _session);

        runner.Stop();
        Assert.Throws<InvalidOperationException>(() => runner.Tell(default(Bar)));
        runner.Start();
        Assert.Throws<InvalidOperationException>(runner.Start);
        runner.Stop();
        Assert.Throws<InvalidOperationException>(() => runner.Tell(default(Bar)));

        Assert.Equal(["started", "stopped"], strategy.Events);
    }

    [Fact]
    public void Order_told_while_it_is_sent_does_not_end_the_turn()
    {
        var strategy = new ScriptedStrategy
        {
            AtBar = self =>
            {
                self.BuyNow(FakeSession.Apple, 10m);
                self.BuyNow(FakeSession.Apple, 20m);
            },
        };
        var runner = Started(strategy);
        _session.AtSubmission = (id, request) =>
        {
            var submission = OrderEvent.Submitted(id, Timestamp.UnixEpoch, in request, Timestamp.MaxValue);
            runner.Tell(Order.From(in submission), in submission);
        };

        runner.Tell(default(Bar));

        Assert.Equal(["started", "bar", "order 1 Submitted", "order 2 Submitted"], strategy.Events);
    }

    [Fact]
    public void Orders_are_refused_outside_an_event()
    {
        var strategy = new ScriptedStrategy();
        var runner = Started(strategy);

        Assert.Throws<InvalidOperationException>(() => strategy.BuyNow(FakeSession.Apple, 10m));
        runner.Stop();

        Assert.Throws<InvalidOperationException>(() => strategy.BuyNow(FakeSession.Apple, 10m));
        Assert.Empty(_session.Lines);
    }

    [Fact]
    public void Orders_are_refused_from_another_thread_during_an_event()
    {
        Exception? refusal = null;
        var strategy = new ScriptedStrategy
        {
            AtBar = self =>
            {
                var other = new Thread(() => refusal = Record.Exception(() => self.BuyNow(FakeSession.Apple, 10m)));
                other.Start();
                other.Join();
                self.BuyNow(FakeSession.Apple, 20m);
            },
        };

        Started(strategy).Tell(default(Bar));

        Assert.IsType<InvalidOperationException>(refusal);
        Assert.Equal(["order 1: Buy 20 of #1 Day"], _session.Lines);
    }

    [Fact]
    public void Failure_of_the_strategy_goes_through_and_ends_its_turn()
    {
        var strategy = new ScriptedStrategy { AtBar = _ => throw new ArithmeticException() };
        var runner = Started(strategy);

        Assert.Throws<ArithmeticException>(() => runner.Tell(default(Bar)));

        Assert.Throws<InvalidOperationException>(() => strategy.BuyNow(FakeSession.Apple, 10m));
        runner.Stop();
        Assert.Equal("stopped", strategy.Events[^1]);
    }

    private StrategyRunner Started(ScriptedStrategy strategy)
    {
        var runner = new StrategyRunner(strategy, _session);
        runner.Start();
        return runner;
    }
}
