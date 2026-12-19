namespace Njord.Domain.Instruments.Terms;

/// <summary>How a floating leg applies its index over a period.</summary>
public enum RateCompounding
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>One fixing per period, as for Euribor.</summary>
    Simple = 1,

    /// <summary>Daily overnight fixings compounded over the period, as for €STR and SOFR swaps.</summary>
    CompoundedInArrears = 2,
}
