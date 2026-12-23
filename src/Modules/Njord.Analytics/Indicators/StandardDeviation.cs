namespace Njord.Analytics.Indicators;

/// <summary>Standard deviation of the last values, divided by their number, as Bollinger does.</summary>
public sealed class StandardDeviation : SeriesIndicator
{
    private readonly RollingWindow _window;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 2.</exception>
    public StandardDeviation(int length)
        => _window = new RollingWindow(CheckLength(length, 2));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _window.Add(value);
        if (_window.IsFull)
        {
            Publish(_window.StandardDeviation(_window.Mean()));
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _window.Rescale(factor);
        RescaleValues(factor);
    }
}
