namespace Njord.Domain.Instruments.Terms;

/// <summary>How a bond repays its face value. Amortizing and callable bonds come later.</summary>
public enum RedemptionType
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>In full at maturity.</summary>
    Bullet = 1,
}
