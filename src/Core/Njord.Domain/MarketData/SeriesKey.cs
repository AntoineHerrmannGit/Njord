using Njord.Domain.Instruments;

namespace Njord.Domain.MarketData;

/// <summary>
/// Identity of a series of market data: one instrument, one type of data, from one source. The history keeps, caches
/// and replays market data series by series.
/// </summary>
public readonly record struct SeriesKey
{
    /// <summary>Creates a key.</summary>
    /// <exception cref="ArgumentException"><paramref name="instrument"/> is not assigned.</exception>
    public SeriesKey(InstrumentId instrument, MarketDataType type, DataSource source)
    {
        if (!instrument.IsAssigned)
        {
            throw new ArgumentException("A series is about an assigned instrument.", nameof(instrument));
        }

        Instrument = instrument;
        Type = type;
        Source = source;
    }

    /// <summary>The instrument.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>The type of data.</summary>
    public MarketDataType Type { get; }

    /// <summary>Where the data comes from.</summary>
    public DataSource Source { get; }

    /// <summary>E.g. <c>#1842/trades/POLYGON</c>.</summary>
    public override string ToString()
        => $"{Instrument}/{Type}/{Source}";
}
