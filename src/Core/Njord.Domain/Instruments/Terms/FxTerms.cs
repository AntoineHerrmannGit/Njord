using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>
/// Terms of a standard foreign exchange product: spot, or a forward of standard tenor. A forward with a specific value
/// date is a negotiated contract, not an instrument. The instrument is quoted in the quote currency.
/// </summary>
public sealed record FxTerms : InstrumentTerms
{
    /// <summary>Creates FX terms.</summary>
    /// <exception cref="ArgumentException">A currency is undefined, or both currencies are the same.</exception>
    public FxTerms(Currency baseCurrency, Currency quoteCurrency, Tenor? forwardTenor = null)
    {
        if (!baseCurrency.IsDefined || !quoteCurrency.IsDefined)
        {
            throw new ArgumentException("An FX pair needs two currencies.", nameof(baseCurrency));
        }

        if (baseCurrency == quoteCurrency)
        {
            throw new ArgumentException($"An FX pair needs two different currencies, not {baseCurrency} twice.", nameof(quoteCurrency));
        }

        if (forwardTenor is { IsDefined: false })
        {
            throw new ArgumentException("The forward tenor is undefined.", nameof(forwardTenor));
        }

        BaseCurrency = baseCurrency;
        QuoteCurrency = quoteCurrency;
        ForwardTenor = forwardTenor;
    }

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Fx;

    /// <summary>Currency bought or sold, e.g. EUR in EUR/USD.</summary>
    public Currency BaseCurrency { get; }

    /// <summary>Currency of the price, e.g. USD in EUR/USD.</summary>
    public Currency QuoteCurrency { get; }

    /// <summary>Tenor of a forward; null for spot.</summary>
    public Tenor? ForwardTenor { get; }

    /// <summary>True for spot.</summary>
    public bool IsSpot
        => ForwardTenor is null;
}
