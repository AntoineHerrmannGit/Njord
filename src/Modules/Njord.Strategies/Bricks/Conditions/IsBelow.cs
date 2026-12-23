using Njord.Domain.MarketData;
using Njord.Strategies.Bricks.Measures;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>Met at each bar where the first measure is below the second.</summary>
public sealed class IsBelow : Comparison
{
    /// <summary>Compares <paramref name="left"/> with <paramref name="right"/>.</summary>
    public IsBelow(Measure left, Measure right)
        : base(left, right)
    {
    }

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
        => Left.Value < Right.Value;
}
