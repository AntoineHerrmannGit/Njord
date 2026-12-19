using System.Collections.ObjectModel;
using Njord.Domain.Numerics;

namespace Njord.Domain.Instruments;

/// <summary>
/// The price steps of an instrument, by price band, e.g. a MiFID II tick size table. A constant tick is a table with a
/// single band, which applies at every price, negative ones included; a table with several bands starts at zero, and a
/// negative price is off its grid. Each threshold is a multiple of the ticks on both sides, so stepping one tick from
/// one band always lands on the grid of the next. Off the hot path: compiled into a <see cref="TickTableSet"/>.
/// </summary>
public sealed record TickTable
{
    /// <summary>Creates a tick table.</summary>
    /// <param name="code">Name of the table, e.g. <c>MIFID2-B6</c>.</param>
    /// <param name="bands">Bands in increasing order of threshold, the first one starting at zero.</param>
    /// <exception cref="ArgumentException">
    /// No band, a first band not starting at zero, thresholds not increasing, or a threshold off the grid of a tick on
    /// either side.
    /// </exception>
    public TickTable(string code, IReadOnlyList<TickBand> bands)
    {
        Code = Guard.Code(code);
        ArgumentNullException.ThrowIfNull(bands);
        if (bands.Count == 0)
        {
            throw new ArgumentException("A tick table needs at least one band.", nameof(bands));
        }

        if (bands[0].From != Price.Zero)
        {
            throw new ArgumentException("The first band of a tick table starts at zero.", nameof(bands));
        }

        for (var index = 1; index < bands.Count; index++)
        {
            var previous = bands[index - 1];
            var band = bands[index];
            if (band.From <= previous.From)
            {
                throw new ArgumentException("The thresholds of a tick table must be strictly increasing.", nameof(bands));
            }

            if (!previous.Tick.IsOnTick(band.From) || !band.Tick.IsOnTick(band.From))
            {
                throw new ArgumentException(
                    $"The threshold {band.From} must be a multiple of the ticks on both sides.", nameof(bands));
            }
        }

        Bands = new ReadOnlyCollection<TickBand>([.. bands]);
    }

    /// <summary>Name of the table.</summary>
    public string Code { get; }

    /// <summary>Bands in increasing order of threshold.</summary>
    public IReadOnlyList<TickBand> Bands { get; }

    /// <summary>True for a single tick at every price.</summary>
    public bool IsConstant
        => Bands.Count == 1;

    /// <summary>A constant tick, applying at every price, negative ones included.</summary>
    public static TickTable Constant(TickSize tick)
        => new($"TICK-{tick.Increment}", [new TickBand(Price.Zero, tick)]);

    /// <summary>The tick at <paramref name="price"/>; false for an undefined price, or a negative price on a banded table.</summary>
    public bool TryGetTick(Price price, out TickSize tick)
    {
        tick = Bands[0].Tick;
        if (!price.IsDefined)
        {
            return false;
        }

        if (IsConstant)
        {
            return true;
        }

        if (price < Price.Zero)
        {
            return false;
        }

        foreach (var band in Bands)
        {
            if (band.From <= price)
            {
                tick = band.Tick;
            }
        }

        return true;
    }

    /// <summary>Two tables are equal when they have the same code and the same bands.</summary>
    public bool Equals(TickTable? other)
        => other is not null && Code == other.Code && Bands.SequenceEqual(other.Bands);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Code);
        foreach (var band in Bands)
        {
            hash.Add(band);
        }

        return hash.ToHashCode();
    }
}
