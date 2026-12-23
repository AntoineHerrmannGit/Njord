namespace Njord.Analytics.Indicators;

/// <summary>A simple moving average, its value, between two bands a number of standard deviations away.</summary>
public sealed class BollingerBands : SeriesIndicator
{
    private readonly RollingMoments _moments;
    private readonly double _width;
    private double _deviation = double.NaN;

    /// <summary>Creates the indicator, over 20 values and 2 standard deviations unless told otherwise.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 2, or <paramref name="width"/> is not positive.</exception>
    public BollingerBands(int length = 20, double width = 2d)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        _moments = new RollingMoments(CheckLength(length, 2));
        _width = width;
    }

    /// <summary>The upper band.</summary>
    public double Upper
        => Value + (_width * _deviation);

    /// <summary>The lower band.</summary>
    public double Lower
        => Value - (_width * _deviation);

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _moments.Add(value);
        if (_moments.IsFull)
        {
            var mean = _moments.Mean;
            _deviation = _moments.StandardDeviation;
            Publish(mean);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _moments.Rescale(factor);
        _deviation *= factor;
        RescaleValues(factor);
    }
}
