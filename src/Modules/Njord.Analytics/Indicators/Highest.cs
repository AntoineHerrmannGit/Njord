namespace Njord.Analytics.Indicators;

/// <summary>The highest of the last values, the current one included. With <see cref="BarInput.High"/>, the top of a Donchian channel.</summary>
public sealed class Highest : SeriesIndicator
{
    private readonly RollingExtreme _extreme;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Highest(int length)
        => _extreme = RollingExtreme.Highest(CheckLength(length));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _extreme.Add(value);
        if (_extreme.IsFull)
        {
            Publish(_extreme.Value);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _extreme.Rescale(factor);
        RescaleValues(factor);
    }
}
