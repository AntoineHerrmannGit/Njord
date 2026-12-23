using Njord.Domain.MarketData;
using Njord.Strategies.Bricks.Measures;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>Met at each bar where the first measure is above the second.</summary>
public sealed class IsAbove : Comparison
{
    /// <summary>Compares <paramref name="left"/> with <paramref name="right"/>.</summary>
    public IsAbove(Measure left, Measure right)
        : base(left, right)
    {
    }

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
        => Left.Value > Right.Value;
}
