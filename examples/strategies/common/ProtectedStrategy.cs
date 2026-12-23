/// <summary>
/// Shared by the examples: the size of a position and its stop, chosen the same way everywhere. A class of the folder
/// common is compiled with each strategy; changing it changes the version of all of them.
/// </summary>
public abstract class ProtectedStrategy : ComposedStrategy
{
    [Parameter(Description = "Part of the portfolio lost when the stop is reached.", Minimum = 0.0001, Maximum = 0.1)]
    public double Risk { get; init; } = 0.01;

    [Parameter(Description = "Distance of the stop, in average ranges (ATR).", Minimum = 0.1)]
    public double StopDistance { get; init; } = 3;

    protected StrategyBuilder Protect(StrategyBuilder strategy)
        => strategy
            .Trade(new RiskFraction(Risk))
            .StopLoss(new AtrMultiple(StopDistance));
}
