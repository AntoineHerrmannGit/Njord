using Njord.Domain.MarketData;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>
/// Met once a number of bars ended since the last exit, or when there was none: a filter that prevents entering again at
/// once after a stop.
/// </summary>
public sealed class OutFor : Condition
{
    private readonly int _bars;

    /// <summary>Creates the condition.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bars"/> is below 1.</exception>
    public OutFor(int bars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bars, 1);
        _bars = bars;
    }

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
    {
        var barsSinceExit = Site.Position.BarsSinceExit;
        return barsSinceExit is null || barsSinceExit.Value >= _bars;
    }
}
