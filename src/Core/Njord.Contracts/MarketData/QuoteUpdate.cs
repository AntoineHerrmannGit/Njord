using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Contracts.MarketData;

/// <summary>Best bid and offer of an instrument, published to the displays (conflated by instrument).</summary>
/// <param name="Instrument">The quoted instrument.</param>
/// <param name="Time">When the venue quoted it.</param>
/// <param name="Bid">Best bid price.</param>
/// <param name="BidSize">Quantity at the best bid.</param>
/// <param name="Ask">Best ask price.</param>
/// <param name="AskSize">Quantity at the best ask.</param>
[BusMessage(BusMessageTypeIds.QuoteUpdate)]
public readonly partial record struct QuoteUpdate(
    InstrumentId Instrument,
    Timestamp Time,
    Price Bid,
    Quantity BidSize,
    Price Ask,
    Quantity AskSize);
