namespace Njord.Domain.Instruments;

/// <summary>
/// What a quoted <see cref="Numerics.Price"/> means for an instrument, so market data and pricing read it correctly.
/// </summary>
public enum QuoteConvention
{
    /// <summary>Not set: never valid for an instrument.</summary>
    None = 0,

    /// <summary>A price in the quote currency per unit: shares, futures, options, index levels, FX rates.</summary>
    Price = 1,

    /// <summary>A clean price in percent of the face value, e.g. 99.50 for a bond.</summary>
    PercentOfPar = 2,

    /// <summary>A yield in percent, e.g. 3.25 for a bond quoted in yield.</summary>
    YieldPercent = 3,

    /// <summary>A rate in percent, e.g. 2.345 for a swap rate or a repo rate, or a spread for a basis swap.</summary>
    RatePercent = 4,

    /// <summary>A normal (Bachelier) volatility in basis points, e.g. 85.2 for a swaption.</summary>
    NormalVolatilityBp = 5,
}
