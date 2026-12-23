/// <summary>Follows the trend: holds the share while its fast average is above its slow one.</summary>
public sealed class Crossover : ProtectedStrategy
{
    [Parameter(Description = "Bars of the fast average.", Minimum = 1)]
    public int Fast { get; init; } = 20;

    [Parameter(Description = "Bars of the slow average.", Minimum = 2)]
    public int Slow { get; init; } = 50;

    protected override IEnumerable<string> CheckParameters()
    {
        if (Fast >= Slow)
        {
            yield return "fast must be below slow.";
        }
    }

    protected override void Compose(StrategyBuilder strategy)
        => Protect(strategy)
            .BuyWhen(new CrossesAbove(new Sma(Fast), new Sma(Slow)))
            .ExitWhen(new CrossesBelow(new Sma(Fast), new Sma(Slow)));
}
