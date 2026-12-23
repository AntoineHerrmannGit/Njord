using Njord.Domain.MarketData;
using Njord.Strategies.Bricks.Measures;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>Met at the bar where the first measure passes above the second, and only at this one. Touching it is not enough.</summary>
public sealed class CrossesAbove : Comparison
{
    private readonly CrossingDetector _detector = new();

    /// <summary>Compares <paramref name="left"/> with <paramref name="right"/>.</summary>
    public CrossesAbove(Measure left, Measure right)
        : base(left, right)
    {
    }

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
        => _detector.IsCrossedUp(Left.Value, Right.Value);
}
