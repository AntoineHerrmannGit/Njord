namespace Njord.Domain.CorporateActions;

/// <summary>Which corporate actions a price series is adjusted for, backwards from its latest value.</summary>
public enum PriceAdjustment
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Raw prices, as traded: what a backtest trades.</summary>
    Raw = 1,

    /// <summary>Adjusted for capital changes: splits, stock dividends, rights issues and spin-offs.</summary>
    Capital = 2,

    /// <summary>Adjusted for capital changes and cash dividends: a total-return series.</summary>
    TotalReturn = 3,
}
