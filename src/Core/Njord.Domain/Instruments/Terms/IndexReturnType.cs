namespace Njord.Domain.Instruments.Terms;

/// <summary>Whether an index reinvests dividends.</summary>
public enum IndexReturnType
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Price only.</summary>
    PriceReturn = 1,

    /// <summary>Dividends reinvested.</summary>
    TotalReturn = 2,
}
