namespace Njord.Analytics.Indicators;

/// <summary>Weighted moving average: the last value counts <c>length</c> times, the one before <c>length - 1</c> times, and so on.</summary>
public sealed class Wma : SeriesIndicator
{
    private readonly RollingWeightedMean _mean;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Wma(int length)
        => _mean = new RollingWeightedMean(CheckLength(length));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _mean.Add(value);
        if (_mean.IsFull)
        {
            Publish(_mean.Value);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _mean.Rescale(factor);
        RescaleValues(factor);
    }
}
