using Njord.Strategies;
using Njord.Strategies.Parameters;

namespace Njord.Business.Tests.Strategies;

/// <summary>
/// A quant writes a strategy against the strategy API only, and its user sets its parameters by name: the same class
/// will run in a backtest and live (STRAT-02, STRAT-03).
/// </summary>
public sealed class StrategyWritingTests
{
    [Fact]
    public void Strategy_enters_on_a_breakout_and_leaves_when_the_trend_is_over()
    {
        // Given a breakout over 3 bars that invests half of the 10 000 dollars
        var session = new PaperSession(Create(("symbol", "EQ:AAPL.US")));

        // When the share breaks out at 104, rises, then falls below its last closes
        session.Play(100m, 102m, 101m, 104m, 108m, 112m, 107m, 106m);

        // Then 48 shares are bought, sold at 106, and the reason is told
        Assert.Equal(["Buy 48 at 104", "Information: Trend over at 106.", "Sell 48 at 106"], session.Journal);
        Assert.Equal(10_096m, session.TotalValue!.Value.Amount);
    }

    [Fact]
    public void Stop_sent_at_the_fill_limits_the_loss()
    {
        // Given a breakout that accepts to lose 2 %
        var session = new PaperSession(Create(("symbol", "EQ:AAPL.US"), ("risk", "0.02")));

        // When the share breaks out at 104, then falls to 101.90, under the stop at 101.92
        session.Play(100m, 102m, 101m, 104m, 101.9m);

        // Then the position is closed by the stop
        Assert.Equal(["Buy 48 at 104", "Sell 48 at 101.9"], session.Journal);
    }

    [Fact]
    public void User_is_told_everything_wrong_in_the_parameters()
    {
        // Given the strategy as its user sees it
        var definition = StrategyDefinition.TryRead(typeof(BreakoutStrategy), out _)!;

        // When the symbol is forgotten, a bound exceeded and a name misspelt
        var strategy = definition.TryCreate(new Dictionary<string, string> { ["length"] = "1", ["invest"] = "0.5" }, out var problems);

        // Then nothing is created and each mistake is named
        Assert.Null(strategy);
        Assert.Equal(
            [
                "BreakoutStrategy has no parameter invest; it has: symbol, length, invested, risk.",
                "symbol must be given.",
                "length must be at least 2, not 1.",
            ],
            problems);
    }

    private static Strategy Create(params (string Name, string Value)[] values)
    {
        var definition = StrategyDefinition.TryRead(typeof(BreakoutStrategy), out _)!;
        return definition.TryCreate(values.ToDictionary(value => value.Name, value => value.Value), out _)!;
    }
}
