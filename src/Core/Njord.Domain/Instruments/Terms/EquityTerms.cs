namespace Njord.Domain.Instruments.Terms;

/// <summary>Terms of a listed equity. Fundamentals are research data, not contract terms.</summary>
public sealed record EquityTerms : InstrumentTerms
{
    /// <summary>Creates equity terms.</summary>
    /// <exception cref="ArgumentException">The kind is not set.</exception>
    public EquityTerms(EquityKind kind)
        => Kind = Guard.Defined(kind);

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Equity;

    /// <summary>Kind of equity.</summary>
    public EquityKind Kind { get; }
}
