using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.MarketData;

/// <summary>
/// The best bid and offer of an instrument at one instant, with when the venue stamped it and when Njord got it. An
/// empty side has an undefined price (<see cref="Price.Undefined"/>) and a zero size.
/// </summary>
/// <param name="Instrument">The quoted instrument.</param>
/// <param name="ExchangeTime">When the venue stamped the quote.</param>
/// <param name="ReceiveTime">
/// When Njord, or the data provider for history, received it; a backtest uses it to simulate the delay of the feed.
/// </param>
/// <param name="Bid">Best bid price, or <see cref="Price.Undefined"/> when nobody bids.</param>
/// <param name="BidSize">Quantity at the best bid.</param>
/// <param name="Ask">Best ask price, or <see cref="Price.Undefined"/> when nobody offers.</param>
/// <param name="AskSize">Quantity at the best ask.</param>
public readonly record struct Quote(
    InstrumentId Instrument,
    Timestamp ExchangeTime,
    Timestamp ReceiveTime,
    Price Bid,
    Quantity BidSize,
    Price Ask,
    Quantity AskSize) : IMarketDataEvent
{
    /// <summary>The exchange time.</summary>
    public Timestamp EventTime
        => ExchangeTime;
}
