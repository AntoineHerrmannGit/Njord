namespace Njord.Analytics.Indicators;

/// <summary>
/// Exponential moving average: recent values count more, with a weight of 2 / (length + 1). It starts with the plain
/// average of the first values.
/// </summary>
public sealed class Ema : SeriesIndicator
{
    private readonly SmoothedAverage _average;

    /// <summary>Creates the indicator.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Ema(int length)
        => _average = SmoothedAverage.Exponential(CheckLength(length));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _average.Add(value);
        if (_average.IsReady)
        {
            Publish(_average.Value);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _average.Rescale(factor);
        RescaleValues(factor);
    }
}
