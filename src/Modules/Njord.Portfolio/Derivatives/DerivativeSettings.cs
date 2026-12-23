namespace Njord.Portfolio.Derivatives;

/// <summary>How options and futures end.</summary>
public sealed record DerivativeSettings
{
    /// <summary>
    /// Smallest intrinsic value, in points of price, from which an option is exercised at its expiry. One cent, as
    /// American clearing does.
    /// </summary>
    public decimal ExerciseThreshold { get; init; } = 0.01m;

    /// <summary>Fee of an exercise, an assignment or a final settlement, per contract, in the currency of the contract.</summary>
    public decimal FeePerContract { get; init; }

    /// <summary>
    /// True when a call sold is assigned the evening before a dividend worth more than the time value left: its holder
    /// then gains by taking the share.
    /// </summary>
    public bool AssignsBeforeDividends { get; init; } = true;
}
