namespace Njord.Analytics.Indicators;

/// <summary>Simple moving average: the plain average of the last values.</summary>
public sealed class Sma : SeriesIndicator
{
    private readonly RollingWindow _window;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Sma(int length)
        => _window = new RollingWindow(CheckLength(length, 1));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _window.Add(value);
        if (_window.IsFull)
        {
            Publish(_window.Mean());
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _window.Rescale(factor);
        RescaleValues(factor);
    }
}
