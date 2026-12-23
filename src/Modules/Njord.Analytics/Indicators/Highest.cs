namespace Njord.Analytics.Indicators;

/// <summary>The highest of the last values, the current one included. With <see cref="BarInput.High"/>, the top of a Donchian channel.</summary>
public sealed class Highest : SeriesIndicator
{
    private readonly RollingWindow _window;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Highest(int length)
        => _window = new RollingWindow(CheckLength(length, 1));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _window.Add(value);
        if (_window.IsFull)
        {
            Publish(_window.Highest());
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _window.Rescale(factor);
        RescaleValues(factor);
    }
}
