namespace Njord.Portfolio;

/// <summary>What trading an instrument does to the cash, and what holding it is worth.</summary>
public enum PositionKind
{
    /// <summary>Paid in full and owned: shares, funds, options. Worth its market value.</summary>
    Owned = 1,

    /// <summary>
    /// Nothing is paid at the trade: only gains and losses move the cash, when it is closed and at the end of each day.
    /// Worth the profit not paid yet: futures.
    /// </summary>
    SettledByDifference = 2,

    /// <summary>
    /// One currency is exchanged for another, and both are in the cash: worth nothing more. The quantity and the
    /// profit of the position are only informative.
    /// </summary>
    CurrencyExchange = 3,
}
