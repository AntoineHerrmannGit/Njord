using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.MarketData;

/// <summary>
/// A time bar: open, high, low, close and volume of an instrument over one period. Its prices are consistent (the low
/// is the lowest, the high the highest); a bar is only known once its period is over, at <see cref="End"/>.
/// </summary>
public readonly record struct Bar : IMarketDataEvent
{
    /// <summary>Creates a bar.</summary>
    /// <exception cref="ArgumentException">
    /// A price is undefined, the low is above another price, the high below another price, the volume is negative, or
    /// <paramref name="start"/> is not on a boundary of the period.
    /// </exception>
    public Bar(
        InstrumentId instrument,
        BarPeriod period,
        Timestamp start,
        Price open,
        Price high,
        Price low,
        Price close,
        Quantity volume)
    {
        if (!open.IsDefined || !high.IsDefined || !low.IsDefined || !close.IsDefined)
        {
            throw new ArgumentException($"A bar of {instrument} at {start} has an undefined price.", nameof(open));
        }

        var lowIsLowest = low <= open && low <= close && low <= high;
        var highIsHighest = high >= open && high >= close;
        if (!lowIsLowest || !highIsHighest)
        {
            throw new ArgumentException(
                $"A bar of {instrument} at {start} has inconsistent prices (O {open}, H {high}, L {low}, C {close}).",
                nameof(high));
        }

        if (volume < Quantity.Zero)
        {
            throw new ArgumentException($"A bar of {instrument} at {start} has a negative volume ({volume}).", nameof(volume));
        }

        if (start.Nanoseconds % period.Length.Nanoseconds != 0)
        {
            throw new ArgumentException($"A {period} bar cannot start at {start}.", nameof(start));
        }

        Instrument = instrument;
        Period = period;
        Start = start;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
    }

    /// <summary>The instrument.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>Length of the bar.</summary>
    public BarPeriod Period { get; }

    /// <summary>First instant of the bar, included.</summary>
    public Timestamp Start { get; }

    /// <summary>End of the bar, excluded: the instant the bar becomes known.</summary>
    public Timestamp End
        => Start + Period.Length;

    /// <summary>The start of the bar.</summary>
    public Timestamp EventTime
        => Start;

    /// <summary>Price of the first trade.</summary>
    public Price Open { get; }

    /// <summary>Highest traded price.</summary>
    public Price High { get; }

    /// <summary>Lowest traded price.</summary>
    public Price Low { get; }

    /// <summary>Price of the last trade.</summary>
    public Price Close { get; }

    /// <summary>Quantity traded over the bar.</summary>
    public Quantity Volume { get; }
}
