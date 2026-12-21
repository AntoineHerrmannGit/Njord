namespace Njord.Domain.MarketData;

/// <summary>The kinds of market data the history keeps (DATA-05).</summary>
public enum MarketDataKind
{
    /// <summary>Trades printed by the venue.</summary>
    Trades = 1,

    /// <summary>Best bid and offer.</summary>
    Quotes = 2,

    /// <summary>Time bars of one period.</summary>
    Bars = 3,
}
