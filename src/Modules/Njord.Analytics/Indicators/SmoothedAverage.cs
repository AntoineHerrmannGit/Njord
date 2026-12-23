namespace Njord.Analytics.Indicators;

/// <summary>
/// An average that gives a fixed weight to each new value and the rest to its past. It starts with the plain average of
/// the first values, as most tools do.
/// </summary>
internal sealed class SmoothedAverage
{
    private readonly int _length;
    private readonly double _weight;
    private double _sumOfFirsts;
    private int _count;

    private SmoothedAverage(int length, double weight)
    {
        _length = length;
        _weight = weight;
    }

    /// <summary>The average; <see cref="double.NaN"/> before <see cref="IsReady"/>.</summary>
    public double Value { get; private set; } = double.NaN;

    /// <summary>True once the first values were all received.</summary>
    public bool IsReady
        => _count >= _length;

    /// <summary>The exponential average: weight 2 / (length + 1).</summary>
    public static SmoothedAverage Exponential(int length)
        => new(length, 2d / (length + 1));

    /// <summary>The average of Wilder, slower: weight 1 / length. RSI, ATR and ADX are defined with it.</summary>
    public static SmoothedAverage Wilder(int length)
        => new(length, 1d / length);

    public void Add(double value)
    {
        if (IsReady)
        {
            Value += _weight * (value - Value);
            return;
        }

        _count++;
        _sumOfFirsts += value;
        if (IsReady)
        {
            Value = _sumOfFirsts / _length;
        }
    }

    public void Rescale(double factor)
    {
        _sumOfFirsts *= factor;
        Value *= factor;
    }
}
