namespace Njord.Domain.Instruments.Terms;

/// <summary>Terms of an index: quoted and used as an underlying, but not tradable itself.</summary>
public sealed record IndexTerms : InstrumentTerms
{
    /// <summary>Creates index terms.</summary>
    /// <exception cref="ArgumentException">The return type is not set.</exception>
    public IndexTerms(IndexReturnType returnType)
        => ReturnType = Guard.Defined(returnType);

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Index;

    /// <summary>Whether dividends are reinvested.</summary>
    public IndexReturnType ReturnType { get; }
}
