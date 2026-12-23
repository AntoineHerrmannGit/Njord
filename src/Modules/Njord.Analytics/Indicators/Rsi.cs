namespace Njord.Analytics.Indicators;

/// <summary>
/// Relative strength index of Wilder: from 0 when the last moves were all falls to 100 when they were all rises; 50
/// when nothing moved. Usually read as overbought above 70 and oversold below 30.
/// </summary>
public sealed class Rsi : SeriesIndicator
{
    private readonly SmoothedAverage _gains;
    private readonly SmoothedAverage _losses;
    private double _last = double.NaN;

    /// <summary>Creates the indicator over <paramref name="length"/> moves, 14 as Wilder does.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Rsi(int length = 14)
    {
        _gains = SmoothedAverage.Wilder(CheckLength(length));
        _losses = SmoothedAverage.Wilder(length);
    }

    /// <inheritdoc />
    protected override void Add(double value)
    {
        var move = value - _last;
        _last = value;
        if (double.IsNaN(move))
        {
            return;
        }

        _gains.Add(Math.Max(move, 0d));
        _losses.Add(Math.Max(-move, 0d));
        if (!_gains.IsReady)
        {
            return;
        }

        var moves = _gains.Value + _losses.Value;
        Publish(moves == 0d ? 50d : 100d * _gains.Value / moves);
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _last *= factor;
        _gains.Rescale(factor);
        _losses.Rescale(factor);
    }
}
