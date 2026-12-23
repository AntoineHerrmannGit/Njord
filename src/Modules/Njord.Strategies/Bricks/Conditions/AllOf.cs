using Njord.Domain.MarketData;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>Met when all its conditions are, at the same bar.</summary>
public sealed class AllOf : Condition
{
    private readonly Condition[] _conditions;

    /// <summary>Groups <paramref name="conditions"/>.</summary>
    /// <exception cref="ArgumentException">There is none.</exception>
    public AllOf(params Condition[] conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        if (conditions.Length == 0)
        {
            throw new ArgumentException("At least one condition is needed.", nameof(conditions));
        }

        _conditions = conditions;
    }

    /// <summary>The name of the brick and of its conditions.</summary>
    public override string ToString()
        => $"AllOf({string.Join(", ", _conditions.Select(condition => condition.ToString()))})";

    /// <inheritdoc />
    protected internal override void Connect(BrickSite site)
    {
        foreach (var condition in _conditions)
        {
            site.Use(condition);
        }
    }

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
        => Array.TrueForAll(_conditions, condition => condition.IsMet);
}
