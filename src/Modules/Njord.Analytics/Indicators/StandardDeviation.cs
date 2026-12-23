namespace Njord.Analytics.Indicators;

/// <summary>Standard deviation of the last values, divided by their number, as Bollinger does.</summary>
public sealed class StandardDeviation : SeriesIndicator
{
    private readonly RollingMoments _moments;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 2.</exception>
    public StandardDeviation(int length)
        => _moments = new RollingMoments(CheckLength(length, 2));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _moments.Add(value);
        if (_moments.IsFull)
        {
            Publish(_moments.StandardDeviation);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _moments.Rescale(factor);
        RescaleValues(factor);
    }
}
