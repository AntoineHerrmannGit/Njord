using Njord.Analytics.Indicators;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Strategies.Running;

namespace Njord.Strategies.Tests;

public sealed class FollowedIndicatorTests
{
    private static readonly DateOnly _exDate = new(2026, 12, 14);
    private static readonly BarPeriod _oneMinute = new(TimeSpanNs.FromSeconds(60));

    private readonly FakeSession _session = new();
    private readonly List<double> _seen = [];
    private Sma _average = null!;

    [Fact]
    public void Strategy_sees_the_indicator_with_the_bar_it_is_told_of()
    {
        var runner = Start(strategy => _average = strategy.FollowAverage(FakeSession.Apple));

        runner.Tell(Bar(FakeSession.Apple, 10m));
        runner.Tell(Bar(FakeSession.Index, 500m));
        runner.Tell(Bar(FakeSession.Apple, 20m));

        Assert.Equal([double.NaN, double.NaN, 15d], _seen);
    }

    [Fact]
    public void Bars_of_two_lengths_must_be_told_apart()
    {
        var runner = Start(strategy => _average = strategy.FollowAverage(FakeSession.Apple, _oneMinute));
        runner.Tell(Bar(FakeSession.Apple, 10m, _oneMinute));
        runner.Tell(Bar(FakeSession.Apple, 99m));
        runner.Tell(Bar(FakeSession.Apple, 20m, _oneMinute));
        Assert.Equal(15d, _average.Value);

        var ambiguous = Start(strategy => _average = strategy.FollowAverage(FakeSession.Apple));
        ambiguous.Tell(Bar(FakeSession.Apple, 10m, _oneMinute));
        Assert.Throws<InvalidOperationException>(() => ambiguous.Tell(Bar(FakeSession.Apple, 99m)));
    }

    [Fact]
    public void Split_restates_the_indicator_and_a_dividend_or_another_share_does_not()
    {
        var split = new Split(FakeSession.Apple, _exDate, Timestamp.UnixEpoch, new ShareRatio(4, 1));
        var runner = Start(strategy => _average = strategy.FollowAverage(FakeSession.Apple));
        runner.Tell(split);
        runner.Tell(Bar(FakeSession.Apple, 80m));
        runner.Tell(Bar(FakeSession.Apple, 120m));

        runner.Tell(new CashDividend(FakeSession.Apple, _exDate, Timestamp.UnixEpoch, new Money(1m, new Currency("USD")), _exDate));
        runner.Tell(new Split(FakeSession.Index, _exDate, Timestamp.UnixEpoch, new ShareRatio(2, 1)));
        Assert.Equal(100d, _average.Value);
        runner.Tell(split);

        Assert.Equal(25d, _average.Value);
        Assert.Empty(_session.Lines);
    }

    [Fact]
    public void Change_of_capital_that_cannot_be_restated_is_told_to_the_user()
    {
        var runner = Start(strategy => _average = strategy.FollowAverage(FakeSession.Apple));
        runner.Tell(Bar(FakeSession.Apple, 80m));

        runner.Tell(new SpinOff(FakeSession.Apple, _exDate, Timestamp.UnixEpoch, new InstrumentId(9), new ShareRatio(1, 3)));

        Assert.StartsWith("Warning: Sma on EQ:AAPL.US mixes prices", Assert.Single(_session.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public void Indicator_followed_twice_or_on_an_unknown_instrument_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Start(strategy => strategy.FollowTwice(FakeSession.Apple)));
        Assert.Throws<ArgumentException>(() => Start(strategy => strategy.FollowAverage(new InstrumentId(9))));
    }

    private StrategyRunner Start(Action<ScriptedStrategy> atStart)
    {
        var strategy = new ScriptedStrategy { AtStart = atStart, AtBar = _ => _seen.Add(_average.Value) };
        var runner = new StrategyRunner(strategy, _session);
        runner.Start();
        return runner;
    }

    private static Bar Bar(InstrumentId instrument, decimal close, BarPeriod? period = null)
    {
        var price = Price.FromDecimal(close);
        return new Bar(instrument, period ?? BarPeriod.OneDay, Timestamp.UnixEpoch, price, price, price, price, Quantity.Zero);
    }
}
