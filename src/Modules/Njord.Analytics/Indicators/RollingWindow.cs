namespace Njord.Analytics.Indicators;

/// <summary>The last values of a series, in a ring: a new value takes the place of the oldest one.</summary>
internal sealed class RollingWindow
{
    private readonly double[] _values;
    private int _oldest;

    /// <summary>Creates a window of <paramref name="length"/> values.</summary>
    public RollingWindow(int length)
        => _values = new double[length];

    /// <summary>Number of values held, up to the length.</summary>
    public int Count { get; private set; }

    /// <summary>True when the window holds as many values as its length.</summary>
    public bool IsFull
        => Count == _values.Length;

    /// <summary>
    /// True once every <c>length</c> values, from the first time the window is full: when to compute a running sum again
    /// for a cost that, spread over the values, does not depend on the length.
    /// </summary>
    public bool IsRenewed
        => IsFull && _oldest == 0;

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
        _oldest++;
        if (_oldest == _values.Length)
        {
            _oldest = 0;
        }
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
