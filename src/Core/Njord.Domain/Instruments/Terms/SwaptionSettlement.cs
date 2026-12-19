namespace Njord.Domain.Instruments.Terms;

/// <summary>How a swaption settles at exercise.</summary>
public enum SwaptionSettlement
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Entry into the underlying swap.</summary>
    Physical = 1,

    /// <summary>Cash, valued with the par yield method.</summary>
    CashParYield = 2,

    /// <summary>Cash, valued on the collateralized swap curve.</summary>
    CashCollateralized = 3,
}
