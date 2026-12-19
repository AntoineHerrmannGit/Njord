namespace Njord.Domain.Instruments.Terms;

/// <summary>Specific collateral: one given bond, as in special repo.</summary>
public sealed record SpecificCollateral : RepoCollateral
{
    /// <summary>Creates specific collateral.</summary>
    /// <exception cref="ArgumentException"><paramref name="bond"/> is not assigned.</exception>
    public SpecificCollateral(InstrumentId bond)
        => Bond = Guard.Assigned(bond);

    /// <summary>The bond delivered as collateral.</summary>
    public InstrumentId Bond { get; }
}
