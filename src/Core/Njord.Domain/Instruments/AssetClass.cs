namespace Njord.Domain.Instruments;

/// <summary>Broad category of an instrument, which decides its specific terms (expiry, strike, currency pair…).</summary>
public enum AssetClass
{
    /// <summary>Not set: never valid for an instrument.</summary>
    None = 0,

    /// <summary>Shares, ETFs and other listed equity.</summary>
    Equity = 1,

    /// <summary>Listed futures.</summary>
    Future = 2,

    /// <summary>Listed options.</summary>
    Option = 3,

    /// <summary>Foreign exchange: spot and forwards.</summary>
    Fx = 4,

    /// <summary>Bonds and other debt securities.</summary>
    Bond = 5,

    /// <summary>Indices: not tradable themselves, but quoted and used as underlyings.</summary>
    Index = 6,

    /// <summary>Repurchase agreements: standard repos of given term and collateral.</summary>
    Repo = 7,

    /// <summary>Swaps: interest rate, overnight index, basis and cross-currency swaps of standard tenor.</summary>
    Swap = 8,

    /// <summary>Swaptions: options to enter a standard swap.</summary>
    Swaption = 9,
}
