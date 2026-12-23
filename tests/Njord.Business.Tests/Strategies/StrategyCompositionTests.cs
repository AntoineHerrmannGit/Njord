using Njord.Strategies;
using Njord.Strategies.Parameters;

namespace Njord.Business.Tests.Strategies;

/// <summary>A strategy is assembled from standard bricks, without writing an order (STRAT-06).</summary>
public sealed class StrategyCompositionTests
{
    [Fact]
    public void Loss_stays_within_the_risk_accepted()
    {
        // Given a strategy that accepts to lose 1 % of a portfolio of 10 000, with a stop 10 % away
        var session = new PaperSession(new TrendStrategy());

        // When it buys a rise that turns at once
        session.Play(100m, 100m, 100m, 100m, 104m, 93m);

        // Then 9 shares were bought, and less than 100 is lost
        Assert.Equal(
            ["Information: EQ:AAPL.US: buys 9, CrossesAbove.", "Buy 9 at 104", "Sell 9 at 93"],
            session.Journal);
        Assert.Equal(9_901m, session.TotalValue!.Value.Amount);
    }

    [Fact]
    public void Profit_is_protected_through_a_split()
    {
        // Given a strategy that holds the share, with a stop that follows it
        var session = new PaperSession(new TrendStrategy());
        session.Play(100m, 100m, 100m, 100m, 104m);

        // When the share is split 4 for 1, rises to 30, then loses more than 10 %
        session.Split(4);
        session.Play(26m, 30m);
        Assert.Equal(36m, session.PositionOn(session.Instruments[0].Id).Quantity.ToDecimal());
        session.Play(26.5m);

        // Then the split sold nothing, and the stop closed the 36 shares with a profit
        Assert.Equal("Sell 36 at 26.5", session.Journal[^1]);
        Assert.Equal(3, session.Journal.Count);
        Assert.True(session.TotalValue!.Value.Amount > 10_000m);
    }

    [Fact]
    public void User_sets_the_parameters_of_the_bricks()
    {
        // Given the strategy as its user chooses it, with twice the risk
        var definition = StrategyDefinition.TryRead(typeof(TrendStrategy), out _);
        Strategy? strategy = definition!.TryCreate(new Dictionary<string, string> { ["risk"] = "0.02" }, out var problems);
        Assert.Empty(problems);

        // When it buys
        var session = new PaperSession(strategy!);
        session.Play(100m, 100m, 100m, 100m, 104m);

        // Then it buys twice as much
        Assert.Contains("Buy 19 at 104", session.Journal);
    }
}
