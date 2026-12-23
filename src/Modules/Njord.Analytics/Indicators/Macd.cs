namespace Njord.Analytics.Indicators;

/// <summary>
/// Moving average convergence divergence: the fast exponential average minus the slow one, and the average of this gap.
/// It is ready when all three are.
/// </summary>
public sealed class Macd : SeriesIndicator
{
    private readonly SmoothedAverage _fast;
    private readonly SmoothedAverage _slow;
    private readonly SmoothedAverage _signal;

    /// <summary>Creates the indicator, with the usual lengths unless told otherwise.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A length is below 1, or <paramref name="slow"/> is not above <paramref name="fast"/>.</exception>
    public Macd(int fast = 12, int slow = 26, int signal = 9)
    {
        _fast = SmoothedAverage.Exponential(CheckLength(fast));
        _slow = SmoothedAverage.Exponential(CheckLength(slow, fast + 1));
        _signal = SmoothedAverage.Exponential(CheckLength(signal));
    }

    /// <summary>The average of <see cref="Indicator.Value"/>; <see cref="double.NaN"/> until ready.</summary>
    public double Signal
        => IsReady ? _signal.Value : double.NaN;

    /// <summary>The gap between the value and its signal: its sign changes when they cross.</summary>
    public double Histogram
        => Value - Signal;

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _fast.Add(value);
        _slow.Add(value);
        if (!_slow.IsReady)
        {
            return;
        }

        var gap = _fast.Value - _slow.Value;
        _signal.Add(gap);
        if (_signal.IsReady)
        {
            Publish(gap);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
    {
        _fast.Rescale(factor);
        _slow.Rescale(factor);
        _signal.Rescale(factor);
        RescaleValues(factor);
    }
}
