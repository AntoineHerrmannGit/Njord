using Njord.Domain.MarketData;

namespace Njord.Strategies.Bricks.Conditions;

/// <summary>A condition written in code, for what no brick does; the events of the strategy are told before.</summary>
/// <param name="name">Its name, in the journal.</param>
/// <param name="rule">Tells whether it is met at the end of a bar.</param>
public sealed class CustomCondition(string name, Func<Bar, bool> rule) : Condition
{
    /// <summary>Its name.</summary>
    public override string ToString()
        => name;

    /// <inheritdoc />
    protected override bool Evaluate(in Bar bar)
        => rule(bar);
}
