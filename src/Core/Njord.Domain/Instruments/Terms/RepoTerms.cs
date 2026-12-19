using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>
/// Terms of a standard repo, quoted as a rate: term, collateral and conventions. The cash amount and the haircut belong
/// to each negotiated repo, not to the standard product.
/// </summary>
public sealed record RepoTerms : InstrumentTerms
{
    /// <summary>Creates repo terms.</summary>
    /// <exception cref="ArgumentException">A field is missing, undefined, not set or negative.</exception>
    public RepoTerms(Tenor term, RepoCollateral collateral, RepoType type, DayCountConvention dayCount, int settlementDays)
    {
        if (!term.IsDefined)
        {
            throw new ArgumentException("A repo needs a term.", nameof(term));
        }

        Term = term;
        Collateral = Guard.NotNull(collateral);
        Type = Guard.Defined(type);
        DayCount = Guard.Defined(dayCount);
        SettlementDays = Guard.NonNegative(settlementDays);
    }

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Repo;

    /// <summary>Term, e.g. <c>1D</c> for overnight, <c>1W</c>.</summary>
    public Tenor Term { get; }

    /// <summary>General or specific collateral.</summary>
    public RepoCollateral Collateral { get; }

    /// <summary>Legal form.</summary>
    public RepoType Type { get; }

    /// <summary>Day count for the repo interest.</summary>
    public DayCountConvention DayCount { get; }

    /// <summary>Business days to the start: 0 for overnight, 1 for tom-next, 2 for spot-next.</summary>
    public int SettlementDays { get; }
}
