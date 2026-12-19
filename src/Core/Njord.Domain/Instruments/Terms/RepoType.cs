namespace Njord.Domain.Instruments.Terms;

/// <summary>Legal form of a repurchase agreement.</summary>
public enum RepoType
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Classic repo: sale and repurchase under a master agreement.</summary>
    Classic = 1,

    /// <summary>Sell/buy-back: two separate trades.</summary>
    BuySellBack = 2,

    /// <summary>Collateral managed by a tri-party agent.</summary>
    TriParty = 3,
}
