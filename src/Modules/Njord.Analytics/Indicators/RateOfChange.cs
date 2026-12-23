namespace Njord.Analytics.Indicators;

/// <summary>
/// Change since the value <c>length</c> updates ago, as a fraction: 0.05 for a rise of 5 %.
/// <see cref="double.NaN"/> when that value was zero.
/// </summary>
public sealed class RateOfChange : SeriesIndicator
{
    private readonly RollingWindow _window;

    /// <summary>Creates the indicator.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public RateOfChange(int length)
        => _window = new RollingWindow(CheckLength(length) + 1);

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _window.Add(value);
        if (_window.IsFull)
        {
            var reference = _window[0];
            Publish(reference == 0d ? double.NaN : (value / reference) - 1d);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
        => _window.Rescale(factor);
}
