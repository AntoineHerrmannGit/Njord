using Njord.Domain.Numerics;

namespace Njord.Domain.Instruments;

/// <summary>A band of a tick table: from <see cref="From"/> upwards, prices move by <see cref="Tick"/>.</summary>
public sealed record TickBand
{
    /// <summary>Creates a band.</summary>
    /// <exception cref="ArgumentException">The threshold or the tick is undefined.</exception>
    public TickBand(Price from, TickSize tick)
    {
        if (!from.IsDefined)
        {
            throw new ArgumentException("The threshold of a band must be defined.", nameof(from));
        }

        if (tick.Increment.Raw <= 0)
        {
            throw new ArgumentException("The tick of a band is undefined.", nameof(tick));
        }

        From = from;
        Tick = tick;
    }

    /// <summary>Lowest price of the band, included.</summary>
    public Price From { get; }

    /// <summary>Price step within the band.</summary>
    public TickSize Tick { get; }
}
