namespace Njord.Domain.Instruments;

/// <summary>The class an <see cref="NjordSymbol"/> starts with, before the colon.</summary>
public enum NjordSymbolClass
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary><c>IDX</c>: an index, quoted but not tradable, such as <c>IDX:SPX</c>.</summary>
    Index = 1,

    /// <summary><c>EQ</c>: a share, by its primary ticker and the country of its market, such as <c>EQ:AAPL.US</c>.</summary>
    Equity = 2,

    /// <summary><c>ETF</c>: an exchange-traded fund, written as a share, such as <c>ETF:SPY.US</c>.</summary>
    Etf = 3,

    /// <summary><c>FX</c>: a currency pair, base then quote, such as <c>FX:EURUSD</c>.</summary>
    Fx = 4,

    /// <summary><c>FUT</c>: a future, by its product and contract month, such as <c>FUT:ES.2027-03</c>.</summary>
    Future = 5,

    /// <summary>
    /// <c>OPT</c>: an option, by the root it is listed under, its expiry, right and strike, such as
    /// <c>OPT:SPXW.2026-12-18.C.6000</c> (settled at the close) next to <c>OPT:SPX.2026-12-18.C.6000</c> (at the open).
    /// </summary>
    Option = 6,
}
