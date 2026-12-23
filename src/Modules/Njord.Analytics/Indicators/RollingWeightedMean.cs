namespace Njord.Analytics.Indicators;

/// <summary>
/// Mean of the last values where the last one counts <c>length</c> times, the one before <c>length - 1</c> times, and so
/// on. When a value comes, each of the others counts once less: removing their plain sum is enough, so that the cost
/// does not depend on the length.
/// </summary>
/// <remarks>The sums are computed again each time all the values were replaced, to drop the rounding errors.</remarks>
internal sealed class RollingWeightedMean
{
    private readonly RollingWindow _window;
    private readonly int _length;
    private readonly double _sumOfWeights;
    private double _sum;
    private double _weightedSum;

    /// <summary>Creates the mean of the last <paramref name="length"/> values.</summary>
    public RollingWeightedMean(int length)
    {
        _window = new RollingWindow(length);
        _length = length;
        _sumOfWeights = length * (length + 1d) / 2d;
    }

    /// <summary>True when as many values as the length were received.</summary>
    public bool IsFull
        => _window.IsFull;

    /// <summary>The mean; it has no meaning before <see cref="IsFull"/>.</summary>
    public double Value
        => _weightedSum / _sumOfWeights;

    /// <summary>Adds a value; the oldest leaves a full window.</summary>
    public void Add(double value)
    {
        if (_window.IsFull)
        {
            _weightedSum += (_length * value) - _sum;
            _sum += value - _window[0];
        }

        _window.Add(value);
        if (_window.IsRenewed)
        {
            ComputeAgain();
        }
    }

    /// <summary>Multiplies every value by <paramref name="factor"/>.</summary>
    public void Rescale(double factor)
    {
        _window.Rescale(factor);
        _sum *= factor;
        _weightedSum *= factor;
    }

    private void ComputeAgain()
    {
        _sum = 0d;
        _weightedSum = 0d;
        for (var position = 0; position < _window.Count; position++)
        {
            var weight = position + 1;
            _sum += _window[position];
            _weightedSum += weight * _window[position];
        }
    }
}
