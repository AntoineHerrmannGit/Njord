namespace Njord.Analytics.Indicators;

/// <summary>Simple moving average: the plain average of the last values.</summary>
public sealed class Sma : SeriesIndicator
{
    private readonly RollingMoments _moments;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Sma(int length)
        => _moments = new RollingMoments(CheckLength(length));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _moments.Add(value);
        if (_moments.IsFull)
        {
            Publish(_moments.Mean);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _moments.Rescale(factor);
        RescaleValues(factor);
    }
}
