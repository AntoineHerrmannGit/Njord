using Njord.Domain.Numerics;

namespace Njord.Domain.Instruments;

/// <summary>
/// How an instrument trades: price steps (a tick table), quantity step and multiplier. The notional of a trade is price × quantity ×
/// multiplier, whatever the asset class, so P&amp;L and risk stay generic. Off the hot path: the multiplier is a
/// <see cref="decimal"/>, converted once for the hot path.
/// </summary>
public sealed record TradingRules
{
    /// <summary>Creates trading rules.</summary>
    /// <exception cref="ArgumentException">
    /// The lot size or the multiplier is not strictly positive.
    /// </exception>
    public TradingRules(TickTable tickTable, Quantity lotSize, decimal multiplier)
    {
        if (!lotSize.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(lotSize), lotSize, "The lot size must be strictly positive.");
        }

        TickTable = Guard.NotNull(tickTable);
        LotSize = lotSize;
        Multiplier = Guard.Positive(multiplier);
    }

    /// <summary>Price steps by price band; a constant tick is a table with a single band.</summary>
    public TickTable TickTable { get; }

    /// <summary>Smallest quantity step, e.g. 1 share, 1 contract, 1 000 units of currency.</summary>
    public Quantity LotSize { get; }

    /// <summary>Value of one point of price for one unit of quantity, e.g. 1 for a share, 50 for an E-mini S&amp;P future.</summary>
    public decimal Multiplier { get; }
}
