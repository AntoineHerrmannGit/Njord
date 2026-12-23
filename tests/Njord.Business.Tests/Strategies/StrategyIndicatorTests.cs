namespace Njord.Business.Tests.Strategies;

/// <summary>A strategy decides on indicators that follow the market for it, whatever happens to the share (ANA-02, STRAT-03).</summary>
public sealed class StrategyIndicatorTests
{
    [Fact]
    public void Strategy_follows_the_crossings_of_two_averages()
    {
        // Given a crossover of the averages over 2 and 4 bars
        var session = new PaperSession(new CrossoverStrategy());

        // When the share rises, then falls
        session.Play(100m, 100m, 100m, 104m, 108m, 100m, 92m);

        // Then it is bought once the averages are known and cross, and sold when they cross back
        Assert.Equal(["Buy 10 at 104", "Sell 10 at 92"], session.Journal);
    }

    [Fact]
    public void Split_is_not_taken_for_a_fall()
    {
        // Given a strategy that holds the share
        var session = new PaperSession(new CrossoverStrategy());
        session.Play(100m, 100m, 100m, 104m);

        // When the share is split 4 for 1, and keeps rising from 26
        session.Split(4);
        session.Play(26.5m, 27m);

        // Then the averages still rise, and nothing is sold
        Assert.Equal(["Buy 10 at 104"], session.Journal);
        Assert.Equal(40m, session.PositionOn(session.Instruments[0].Id).Quantity.ToDecimal());
    }
}
