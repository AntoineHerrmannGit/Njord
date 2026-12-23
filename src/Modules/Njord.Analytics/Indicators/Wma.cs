namespace Njord.Analytics.Indicators;

/// <summary>Weighted moving average: the last value counts <c>length</c> times, the one before <c>length - 1</c> times, and so on.</summary>
public sealed class Wma : SeriesIndicator
{
    private readonly RollingWindow _window;
    private readonly double _sumOfWeights;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Wma(int length)
    {
        _window = new RollingWindow(CheckLength(length));
        _sumOfWeights = length * (length + 1d) / 2d;
    }

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _window.Add(value);
        if (!_window.IsFull)
        {
            return;
        }

        var sum = 0d;
        for (var position = 0; position < _window.Count; position++)
        {
            var weight = position + 1;
            sum += weight * _window[position];
        }

        Publish(sum / _sumOfWeights);
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _window.Rescale(factor);
        RescaleValues(factor);
    }
}
