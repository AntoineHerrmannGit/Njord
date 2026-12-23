using Njord.Domain.MarketData;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>Met once the position is held for a number of bars: a way out when nothing happens.</summary>
public sealed class HeldFor : Condition
{
    private readonly int _bars;

    /// <summary>Creates the condition.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bars"/> is below 1.</exception>
    public HeldFor(int bars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bars, 1);
        _bars = bars;
    }

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
        => !Site.Position.IsFlat && Site.Position.BarsHeld >= _bars;
}
