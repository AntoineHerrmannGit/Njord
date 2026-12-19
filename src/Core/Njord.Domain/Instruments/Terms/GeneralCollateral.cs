namespace Njord.Domain.Instruments.Terms;

/// <summary>General collateral: any security of an eligible basket.</summary>
public sealed record GeneralCollateral : RepoCollateral
{
    /// <summary>Creates general collateral.</summary>
    /// <exception cref="ArgumentException">The basket code is blank or contains white space.</exception>
    public GeneralCollateral(string basketCode)
        => BasketCode = Guard.Code(basketCode);

    /// <summary>Eligible basket, e.g. <c>EUR-GOVT</c>.</summary>
    public string BasketCode { get; }
}
