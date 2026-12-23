using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;

namespace Njord.Execution.Simulation;

/// <summary>
/// Decides whether an order would have been filled by the market, at which price and for how much (BT-04). It only
/// looks at one piece of data, and keeps no state.
/// </summary>
public interface IFillModel
{
    /// <summary>What <paramref name="bar"/>, which started after the order arrived, does to <paramref name="order"/>.</summary>
    FillDecision Match(in Order order, in InstrumentSpec spec, in Bar bar);

    /// <summary>
    /// What <paramref name="trade"/> does to <paramref name="order"/>. <paramref name="isResting"/> is true when the
    /// order already waited in the market, so that others come to its price; false when it just arrived.
    /// </summary>
    FillDecision Match(in Order order, in InstrumentSpec spec, in Trade trade, bool isResting);

    /// <summary>What <paramref name="quote"/> does to <paramref name="order"/>; see the trades for <paramref name="isResting"/>.</summary>
    FillDecision Match(in Order order, in InstrumentSpec spec, in Quote quote, bool isResting);

    /// <summary>
    /// How much the orders of one side can take of <paramref name="marketQuantity"/>: the volume of a bar, or the size
    /// of a trade or of a quote.
    /// </summary>
    Quantity QuantityAvailable(in InstrumentSpec spec, Quantity marketQuantity);
}
