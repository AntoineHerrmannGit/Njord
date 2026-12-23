namespace Njord.Strategies.Parameters;

/// <summary>
/// Marks a property of a strategy that its user sets: public, with <c>{ get; init; }</c>. Its initial value is the
/// default; a <c>required</c> property has none, and must be given. Types: whole and decimal numbers, <c>bool</c>,
/// <c>string</c>, enumerations, <c>TimeSpan</c>, <c>Price</c>, <c>Quantity</c> and <c>NjordSymbol</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ParameterAttribute : Attribute
{
    /// <summary>What it changes, for the user.</summary>
    public string? Description { get; init; }

    /// <summary>The smallest value allowed, of a number; none unless given.</summary>
    public double Minimum { get; init; } = double.NegativeInfinity;

    /// <summary>The largest value allowed, of a number; none unless given.</summary>
    public double Maximum { get; init; } = double.PositiveInfinity;
}
