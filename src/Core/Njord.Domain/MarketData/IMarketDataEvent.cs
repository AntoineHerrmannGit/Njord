using Njord.Domain.Instruments;
using Njord.Domain.Time;

namespace Njord.Domain.MarketData;

/// <summary>An event of a market data series: a trade, a quote or a bar.</summary>
public interface IMarketDataEvent
{
    /// <summary>The instrument the event is about.</summary>
    InstrumentId Instrument { get; }

    /// <summary>
    /// The instant that orders the event in its series and places it in a day of history: the exchange time of a trade
    /// or a quote, the start of a bar.
    /// </summary>
    Timestamp EventTime { get; }
}
