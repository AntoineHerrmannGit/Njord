using Njord.Domain.Numerics;

namespace Njord.Domain.Instruments;

/// <summary>
/// The tick tables of a session, for the hot path. The bands of every table are stored end to end in two arrays
/// (thresholds and ticks), and a table is a range of them, so a table shared by many instruments is stored once.
/// Every operation finds the band of a price by a linear scan (a table has a few bands), with no allocation, no lock
/// and no exception. Operations return false for an undefined price or a negative price on a banded table; an unknown
/// <see cref="TickTableId"/> is a bug.
/// </summary>
public sealed class TickTableSet
{
    private readonly Price[] _thresholds;
    private readonly TickSize[] _ticks;
    private readonly int[] _firstBand;
    private readonly int[] _bandCount;

    /// <summary>Builds the set; the table at index i gets <see cref="TickTableId"/> i.</summary>
    public TickTableSet(IReadOnlyList<TickTable> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var bands = tables.SelectMany(table => table.Bands).ToArray();
        _thresholds = [.. bands.Select(band => band.From)];
        _ticks = [.. bands.Select(band => band.Tick)];
        _firstBand = new int[tables.Count];
        _bandCount = new int[tables.Count];

        var nextBand = 0;
        for (var index = 0; index < tables.Count; index++)
        {
            _firstBand[index] = nextBand;
            _bandCount[index] = tables[index].Bands.Count;
            nextBand += tables[index].Bands.Count;
        }
    }

    /// <summary>A set without tables.</summary>
    public static TickTableSet Empty { get; } = new([]);

    /// <summary>Number of tables.</summary>
    public int Count
        => _firstBand.Length;

    #region Price validation

    /// <summary>The tick at <paramref name="price"/>.</summary>
    public bool TryGetTick(TickTableId table, Price price, out TickSize tick)
    {
        var found = TryFindBand(table, price, out var band);
        tick = _ticks[band];
        return found;
    }

    /// <summary>True when <paramref name="price"/> is on the grid of <paramref name="table"/>.</summary>
    public bool IsOnTick(TickTableId table, Price price)
        => TryGetTick(table, price, out var tick) && tick.IsOnTick(price);

    #endregion

    #region Price rounding

    /// <summary>The highest price on the grid not above <paramref name="price"/>, e.g. for a passive buy.</summary>
    public bool TryRoundDown(TickTableId table, Price price, out Price rounded)
    {
        var found = TryGetTick(table, price, out var tick);
        rounded = found ? tick.RoundDown(price) : price;
        return found;
    }

    /// <summary>The lowest price on the grid not below <paramref name="price"/>, e.g. for a passive sell.</summary>
    public bool TryRoundUp(TickTableId table, Price price, out Price rounded)
    {
        // A threshold is on the grid of the band below, so rounding up never jumps over the next band.
        var found = TryGetTick(table, price, out var tick);
        rounded = found ? tick.RoundUp(price) : price;
        return found;
    }

    /// <summary>
    /// Moves <paramref name="price"/>, on the grid, by <paramref name="ticks"/> ticks (up when positive), using the tick of
    /// each band crossed; false when the price is off the grid or the move goes below zero on a banded table.
    /// </summary>
    public bool TryOffset(TickTableId table, Price price, int ticks, out Price moved)
    {
        moved = price;
        if (!IsOnTick(table, price))
        {
            return false;
        }

        for (var step = 0; step < ticks; step++)
        {
            TryFindBand(table, moved, out var band);
            moved += _ticks[band].Increment;
        }

        for (var step = 0; step > ticks; step--)
        {
            // Stepping down from a threshold uses the tick of the band below it.
            var justBelow = new Price(moved.Raw - 1);
            if (!TryFindBand(table, justBelow, out var band))
            {
                moved = price;
                return false;
            }

            moved -= _ticks[band].Increment;
        }

        return true;
    }

    #endregion

    private bool TryFindBand(TickTableId table, Price price, out int band)
    {
        band = _firstBand[table.Value];
        var count = _bandCount[table.Value];
        if (!price.IsDefined)
        {
            return false;
        }

        // A constant tick applies at every price, negative ones included.
        if (count == 1)
        {
            return true;
        }

        // A banded table starts at zero.
        if (price < Price.Zero)
        {
            return false;
        }

        var lastBand = band + count - 1;
        while (band < lastBand && _thresholds[band + 1] <= price)
        {
            band++;
        }

        return true;
    }
}
