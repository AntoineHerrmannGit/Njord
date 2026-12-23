namespace Njord.Analytics.Indicators;

/// <summary>
/// How far the last value is from the average of the last ones, in standard deviations: 2 is unusually high, -2
/// unusually low. Zero when they are all equal.
/// </summary>
public sealed class ZScore : SeriesIndicator
{
    private readonly RollingMoments _moments;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 2.</exception>
    public ZScore(int length)
        => _moments = new RollingMoments(CheckLength(length, 2));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _moments.Add(value);
        if (!_moments.IsFull)
        {
            return;
        }

        var mean = _moments.Mean;
        var deviation = _moments.StandardDeviation;
        Publish(deviation == 0d ? 0d : (value - mean) / deviation);
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
        => _moments.Rescale(factor);
}
