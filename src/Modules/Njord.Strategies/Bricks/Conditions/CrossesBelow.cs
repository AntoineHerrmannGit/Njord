using Njord.Domain.MarketData;
using Njord.Strategies.Bricks.Measures;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>Met at the bar where the first measure passes below the second, and only at this one. Touching it is not enough.</summary>
public sealed class CrossesBelow : Comparison
{
    private readonly CrossingDetector _detector = new();

    /// <summary>Compares <paramref name="left"/> with <paramref name="right"/>.</summary>
    public CrossesBelow(Measure left, Measure right)
        : base(left, right)
    {
    }

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
        => _detector.IsCrossedUp(Right.Value, Left.Value);
}
