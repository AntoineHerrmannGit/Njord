using Njord.Strategies.Bricks.Measures;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>A condition on two measures.</summary>
public abstract class Comparison : Condition
{
    private protected Comparison(Measure left, Measure right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        Left = left;
        Right = right;
    }

    private protected Measure Left { get; }

    private protected Measure Right { get; }

    /// <inheritdoc />
    protected internal sealed override void Connect(BrickSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        site.Use(Left);
        site.Use(Right);
    }
}
