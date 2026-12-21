using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.MarketData;

/// <summary>A trade printed by a venue: one price and one size, with when the venue stamped it and when Njord got it.</summary>
/// <param name="Instrument">The traded instrument.</param>
/// <param name="ExchangeTime">When the venue stamped the trade.</param>
/// <param name="ReceiveTime">
/// When Njord, or the data provider for history, received it; a backtest uses it to simulate the delay of the feed.
/// </param>
/// <param name="Price">Price of the trade.</param>
/// <param name="Size">Quantity traded, positive.</param>
public readonly record struct Trade(
    InstrumentId Instrument,
    Timestamp ExchangeTime,
    Timestamp ReceiveTime,
    Price Price,
    Quantity Size) : IMarketDataEvent
{
    /// <summary>The exchange time.</summary>
    public Timestamp EventTime
        => ExchangeTime;
}
