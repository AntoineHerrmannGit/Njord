using Njord.Domain.Instruments;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Contracts.MarketData;

/// <summary>Aggregated order book of an instrument, best levels first, published to the displays (conflated by instrument).</summary>
/// <param name="Instrument">The instrument.</param>
/// <param name="Time">When the book was in this state.</param>
/// <param name="Bids">Buy levels, highest price first.</param>
/// <param name="Asks">Sell levels, lowest price first.</param>
[BusMessage(BusMessageTypeIds.BookSnapshot)]
public sealed partial record BookSnapshot(
    InstrumentId Instrument,
    Timestamp Time,
    IReadOnlyList<BookLevel> Bids,
    IReadOnlyList<BookLevel> Asks);
