namespace Njord.Analytics.Indicators;

/// <summary>
/// How far the last value is from the average of the last ones, in standard deviations: 2 is unusually high, -2
/// unusually low. Zero when they are all equal.
/// </summary>
public sealed class ZScore : SeriesIndicator
{
    private readonly RollingWindow _window;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 2.</exception>
    public ZScore(int length)
        => _window = new RollingWindow(CheckLength(length, 2));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _window.Add(value);
        if (!_window.IsFull)
        {
            return;
        }

        var mean = _window.Mean();
        var deviation = _window.StandardDeviation(mean);
        Publish(deviation == 0d ? 0d : (value - mean) / deviation);
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
        => _window.Rescale(factor);
}
