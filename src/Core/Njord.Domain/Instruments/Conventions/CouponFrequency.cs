namespace Njord.Domain.Instruments.Conventions;

/// <summary>Number of payments per year.</summary>
public enum CouponFrequency
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Once a year.</summary>
    Annual = 1,

    /// <summary>Twice a year.</summary>
    SemiAnnual = 2,

    /// <summary>Four times a year.</summary>
    Quarterly = 4,

    /// <summary>Twelve times a year.</summary>
    Monthly = 12,
}
