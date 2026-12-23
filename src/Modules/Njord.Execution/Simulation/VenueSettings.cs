using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Execution.Simulation;

/// <summary>What the simulated venue compares the orders with, and when they reach it.</summary>
/// <param name="ExecutionData">
/// For each tradable instrument, the data that fills its orders; the other data of the instrument is ignored.
/// </param>
/// <param name="OrderDelay">Time an order, or its amendment, takes to reach the venue. Cancellations are immediate.</param>
public sealed record VenueSettings(IReadOnlyDictionary<InstrumentId, MarketDataType> ExecutionData, TimeSpanNs OrderDelay);
