namespace Njord.Analytics.Indicators;

/// <summary>
/// The last numbers of a series. Sums are computed again over the window at each call: a running sum would keep the
/// rounding errors of every number that went through it, and give another result for another start.
/// </summary>
internal sealed class RollingWindow
{
    private readonly double[] _values;
    private int _oldest;

    /// <summary>Creates a window of <paramref name="length"/> numbers.</summary>
    public RollingWindow(int length)
        => _values = new double[length];

    /// <summary>Number of values held, up to the length.</summary>
    public int Count { get; private set; }

    /// <summary>True when the window holds as many values as its length.</summary>
    public bool IsFull
        => Count == _values.Length;

    /// <summary>The value at <paramref name="position"/>, from 0 for the oldest.</summary>
    public double this[int position]
        => _values[(_oldest + position) % _values.Length];

    /// <summary>Adds a value; the oldest leaves a full window.</summary>
    public void Add(double value)
    {
        if (!IsFull)
        {
            _values[Count] = value;
            Count++;
            return;
        }

        _values[_oldest] = value;
        _oldest = (_oldest + 1) % _values.Length;
    }

    /// <summary>Average of the values.</summary>
    public double Mean()
    {
        var sum = 0d;
        for (var position = 0; position < Count; position++)
        {
            sum += this[position];
        }

        return sum / Count;
    }

    /// <summary>Standard deviation of the values around <paramref name="mean"/>, divided by their number.</summary>
    public double StandardDeviation(double mean)
    {
        // The average of equal values may be rounded: they would seem to vary.
        if (Highest() == Lowest())
        {
            return 0d;
        }

        var sum = 0d;
        for (var position = 0; position < Count; position++)
        {
            var gap = this[position] - mean;
            sum += gap * gap;
        }

        return Math.Sqrt(sum / Count);
    }

    /// <summary>The highest value.</summary>
    public double Highest()
    {
        var highest = double.NegativeInfinity;
        for (var position = 0; position < Count; position++)
        {
            highest = Math.Max(highest, this[position]);
        }

        return highest;
    }

    /// <summary>The lowest value.</summary>
    public double Lowest()
    {
        var lowest = double.PositiveInfinity;
        for (var position = 0; position < Count; position++)
        {
            lowest = Math.Min(lowest, this[position]);
        }

        return lowest;
    }

    /// <summary>Multiplies every value by <paramref name="factor"/>.</summary>
    public void Rescale(double factor)
    {
        for (var index = 0; index < Count; index++)
        {
            _values[index] *= factor;
        }
    }
}
