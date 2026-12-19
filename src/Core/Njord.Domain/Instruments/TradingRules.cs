using Njord.Domain.Numerics;

namespace Njord.Domain.Instruments;

/// <summary>
/// How an instrument trades: price step, quantity step and multiplier. The notional of a trade is price × quantity ×
/// multiplier, whatever the asset class, so P&amp;L and risk stay generic. Off the hot path: the multiplier is a
/// <see cref="decimal"/>, converted once for the hot path.
/// </summary>
public sealed record TradingRules
{
    /// <summary>Creates trading rules.</summary>
    /// <exception cref="ArgumentException">
    /// The tick size is undefined, or the lot size or the multiplier is not strictly positive.
    /// </exception>
    public TradingRules(TickSize tickSize, Quantity lotSize, decimal multiplier)
    {
        if (tickSize.Increment.Raw <= 0)
        {
            throw new ArgumentException("The tick size is undefined.", nameof(tickSize));
        }

        if (!lotSize.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(lotSize), lotSize, "The lot size must be strictly positive.");
        }

        TickSize = tickSize;
        LotSize = lotSize;
        Multiplier = Guard.Positive(multiplier);
    }

    /// <summary>Smallest price step.</summary>
    public TickSize TickSize { get; }

    /// <summary>Smallest quantity step, e.g. 1 share, 1 contract, 1 000 units of currency.</summary>
    public Quantity LotSize { get; }

    /// <summary>Value of one point of price for one unit of quantity, e.g. 1 for a share, 50 for an E-mini S&amp;P future.</summary>
    public decimal Multiplier { get; }
}
