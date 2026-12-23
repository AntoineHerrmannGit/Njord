/// <summary>Buys a new highest close, and leaves once the price falls back under its recent lowest one.</summary>
public sealed class Breakout : ProtectedStrategy
{
    [Parameter(Description = "Bars whose highest close must be passed.", Minimum = 2)]
    public int Entry { get; init; } = 20;

    [Parameter(Description = "Bars whose lowest close must hold.", Minimum = 2)]
    public int Exit { get; init; } = 10;

    protected override void Compose(StrategyBuilder strategy)
        => Protect(strategy)
            .BuyWhen(new IsAbove(Measure.Of(BarInput.Close), Measure.Before(new Highest(Entry))))
            .ExitWhen(new IsBelow(Measure.Of(BarInput.Close), Measure.Before(new Lowest(Exit))));
}
