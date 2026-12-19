namespace Njord.Domain.Chains;

/// <summary>How a continuous futures series bridges the price gap between two contracts at a roll.</summary>
public enum ContinuousAdjustment
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Raw prices: the series jumps at each roll.</summary>
    Unadjusted = 1,

    /// <summary>
    /// Earlier prices shifted by the gap (Panama method): keeps price differences and P&amp;L in points; may turn negative.
    /// </summary>
    Difference = 2,

    /// <summary>Earlier prices multiplied by the ratio of the two prices: keeps returns; stays positive.</summary>
    Ratio = 3,
}
