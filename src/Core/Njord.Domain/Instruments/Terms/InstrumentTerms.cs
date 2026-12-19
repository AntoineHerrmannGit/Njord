namespace Njord.Domain.Instruments.Terms;

/// <summary>
/// Terms specific to an asset class, such as the expiry of a future or the legs of a swap. The asset class of an
/// instrument is derived from its terms. Modules read them by pattern matching.
/// </summary>
public abstract record InstrumentTerms
{
    /// <summary>Asset class these terms describe.</summary>
    public abstract AssetClass AssetClass { get; }
}
