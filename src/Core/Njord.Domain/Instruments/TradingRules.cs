using Njord.Domain.Calendars;
using Njord.Domain.Numerics;

namespace Njord.Domain.Instruments;

/// <summary>
/// How an instrument trades: price steps (a tick table), quantity step, multiplier and trading hours. The notional of
/// a trade is price × quantity × multiplier, whatever the asset class, so P&amp;L and risk stay generic. Off the hot
/// path: the multiplier is a <see cref="decimal"/>, converted once for the hot path.
/// </summary>
public sealed record TradingRules
{
    /// <summary>Creates trading rules.</summary>
    /// <exception cref="ArgumentException">
    /// The lot size or the multiplier is not strictly positive.
    /// </exception>
    /// <param name="tickTable">Price steps by price band.</param>
    /// <param name="lotSize">Smallest quantity step.</param>
    /// <param name="multiplier">Value of one point of price for one unit of quantity.</param>
    /// <param name="calendar">Trading hours; null when the instrument trades at any time.</param>
    public TradingRules(TickTable tickTable, Quantity lotSize, decimal multiplier, TradingCalendar? calendar = null)
    {
        if (!lotSize.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(lotSize), lotSize, "The lot size must be strictly positive.");
        }

        TickTable = Guard.NotNull(tickTable);
        LotSize = lotSize;
        Multiplier = Guard.Positive(multiplier);
        Calendar = calendar;
    }

    /// <summary>Price steps by price band; a constant tick is a table with a single band.</summary>
    public TickTable TickTable { get; }

    /// <summary>Smallest quantity step, e.g. 1 share, 1 contract, 1 000 units of currency.</summary>
    public Quantity LotSize { get; }

    /// <summary>Value of one point of price for one unit of quantity, e.g. 1 for a share, 50 for an E-mini S&amp;P future.</summary>
    public decimal Multiplier { get; }

    /// <summary>
    /// Trading hours: sessions and holidays, shared by the instruments that trade on the same hours; null when the
    /// instrument trades at any time, e.g. a crypto-currency pair.
    /// </summary>
    public TradingCalendar? Calendar { get; }
}
