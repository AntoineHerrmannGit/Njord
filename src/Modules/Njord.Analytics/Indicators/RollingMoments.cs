namespace Njord.Analytics.Indicators;

/// <summary>
/// Mean, standard deviation and skewness of the last values. A new value only corrects running sums, so that the cost
/// does not depend on the length.
/// </summary>
/// <remarks>
/// Running sums keep the rounding errors of the values that left. Two things keep these errors negligible: the sums are
/// those of the gaps to a reference close to the values, not of the values themselves, and they are computed again from
/// the window each time all its values were replaced, or as soon as most of what they held has left.
/// </remarks>
internal sealed class RollingMoments
{
    /// <summary>Below this part of the largest sum of squares it was computed from, a variation has lost too many digits.</summary>
    private const double SmallestReliablePart = 1e-4;

    private readonly RollingWindow _window;
    private double _reference;
    private double _sum;
    private double _sumOfSquares;
    private double _sumOfCubes;
    private double _largestSumOfSquares;

    /// <summary>Creates the measures of the last <paramref name="length"/> values.</summary>
    public RollingMoments(int length)
        => _window = new RollingWindow(length);

    /// <summary>True when as many values as the length were received.</summary>
    public bool IsFull
        => _window.IsFull;

    /// <summary>Average of the values.</summary>
    public double Mean
        => _reference + (_sum / _window.Count);

    /// <summary>Standard deviation of the values, divided by their number; exactly zero when they are all equal.</summary>
    public double StandardDeviation
        => Math.Sqrt(Variation / _window.Count);

    /// <summary>
    /// Asymmetry of the values: positive when the largest gaps to the mean are above it, negative when they are below,
    /// zero when they are balanced or when all the values are equal.
    /// </summary>
    public double Skewness
    {
        get
        {
            var deviation = StandardDeviation;
            if (deviation == 0d)
            {
                return 0d;
            }

            var count = _window.Count;
            var meanGap = _sum / count;
            var sumOfCubesAroundMean = _sumOfCubes - (3d * meanGap * _sumOfSquares) + (2d * count * meanGap * meanGap * meanGap);
            return sumOfCubesAroundMean / count / (deviation * deviation * deviation);
        }
    }

    /// <summary>Sum of the squares of the gaps to the mean; a rounding must not make it negative.</summary>
    private double Variation
        => Math.Max(0d, _sumOfSquares - (_sum * _sum / _window.Count));

    /// <summary>Adds a value; the oldest leaves a full window.</summary>
    public void Add(double value)
    {
        if (_window.IsFull)
        {
            Count(_window[0], -1d);
        }
        else if (_window.Count == 0)
        {
            _reference = value;
        }

        _window.Add(value);
        Count(value, 1d);
        _largestSumOfSquares = Math.Max(_largestSumOfSquares, _sumOfSquares);

        var isWornOut = Variation < SmallestReliablePart * _largestSumOfSquares;
        if (_window.IsRenewed || (_window.IsFull && isWornOut))
        {
            ComputeAgain();
        }
    }

    /// <summary>Multiplies every value by <paramref name="factor"/>.</summary>
    public void Rescale(double factor)
    {
        _window.Rescale(factor);
        if (_window.Count > 0)
        {
            ComputeAgain();
        }
    }

    /// <summary>Adds the gap of a value to the sums, or removes it when <paramref name="sign"/> is -1.</summary>
    private void Count(double value, double sign)
    {
        var gap = value - _reference;
        var square = gap * gap;
        _sum += sign * gap;
        _sumOfSquares += sign * square;
        _sumOfCubes += sign * square * gap;
    }

    /// <summary>Computes the sums again from the values held, around their mean.</summary>
    private void ComputeAgain()
    {
        // The mean is computed from gaps too: with equal values they are all zero, and so is the deviation.
        var first = _window[0];
        var sumOfGaps = 0d;
        for (var position = 0; position < _window.Count; position++)
        {
            sumOfGaps += _window[position] - first;
        }

        _reference = first + (sumOfGaps / _window.Count);
        _sum = 0d;
        _sumOfSquares = 0d;
        _sumOfCubes = 0d;
        for (var position = 0; position < _window.Count; position++)
        {
            Count(_window[position], 1d);
        }

        _largestSumOfSquares = _sumOfSquares;
    }
}
