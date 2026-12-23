using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>
/// Stochastic oscillator: where the close stands in the range of the last bars, from 0 at the lowest (%K) to 100 at the
/// highest, and its average (%D); 50 when the price did not move. It is ready when both are.
/// </summary>
public sealed class Stochastic : Indicator
{
    private readonly RollingWindow _highs;
    private readonly RollingWindow _lows;
    private readonly RollingWindow _positions;

    /// <summary>Creates the indicator over 14 bars, averaged over 3, unless told otherwise.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A length is below 1.</exception>
    public Stochastic(int length = 14, int smoothing = 3)
    {
        _highs = new RollingWindow(CheckLength(length));
        _lows = new RollingWindow(length);
        _positions = new RollingWindow(CheckLength(smoothing));
    }

    /// <summary>The average of the last values (%D); <see cref="double.NaN"/> until ready.</summary>
    public double Signal
        => IsReady ? _positions.Mean() : double.NaN;

    /// <inheritdoc />
    public override void Update(in Bar bar)
    {
        _highs.Add(bar.High.ToDouble());
        _lows.Add(bar.Low.ToDouble());
        if (!_highs.IsFull)
        {
            return;
        }

        var lowest = _lows.Lowest();
        var range = _highs.Highest() - lowest;
        var position = range == 0d ? 50d : 100d * (bar.Close.ToDouble() - lowest) / range;
        _positions.Add(position);
        if (_positions.IsFull)
        {
            Publish(position);
        }
    }

    /// <inheritdoc />
    protected override void RescaleHistory(double priceFactor, double volumeFactor)
    {
        _highs.Rescale(priceFactor);
        _lows.Rescale(priceFactor);
    }
}
