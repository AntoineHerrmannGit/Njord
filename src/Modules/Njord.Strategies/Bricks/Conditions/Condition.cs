using Njord.Domain.MarketData;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>
/// Something that is true or not at the end of each bar: a signal, a filter, a reason to leave. It is evaluated at every
/// bar, even when nobody asks, so that it can remember the bars before.
/// </summary>
public abstract class Condition : Brick
{
    /// <summary>True when it was met at the last bar.</summary>
    public bool IsMet { get; private set; }

    /// <summary>Tells whether the condition is met at the end of <paramref name="bar"/>.</summary>
    protected abstract bool Evaluate(in Bar bar);

    /// <inheritdoc />
    protected internal sealed override void Update(in Bar bar)
        => IsMet = Evaluate(in bar);
}
