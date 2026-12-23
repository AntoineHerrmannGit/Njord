using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>
/// Stochastic oscillator: where the close stands in the range of the last bars, from 0 at the lowest (%K) to 100 at the
/// highest, and its average (%D); 50 when the price did not move. It is ready when both are.
/// </summary>
public sealed class Stochastic : Indicator
{
    private readonly RollingExtreme _highest;
    private readonly RollingExtreme _lowest;
    private readonly RollingMoments _positions;

    /// <summary>Creates the indicator over 14 bars, averaged over 3, unless told otherwise.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A length is below 1.</exception>
    public Stochastic(int length = 14, int smoothing = 3)
    {
        _highest = RollingExtreme.Highest(CheckLength(length));
        _lowest = RollingExtreme.Lowest(length);
        _positions = new RollingMoments(CheckLength(smoothing));
    }

    /// <summary>The average of the last values (%D); <see cref="double.NaN"/> until ready.</summary>
    public double Signal
        => IsReady ? _positions.Mean : double.NaN;

    /// <inheritdoc />
    public override void Update(in Bar bar)
    {
        _highest.Add(bar.High.ToDouble());
        _lowest.Add(bar.Low.ToDouble());
        if (!_highest.IsFull)
        {
            return;
        }

        var lowest = _lowest.Value;
        var range = _highest.Value - lowest;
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
        _highest.Rescale(priceFactor);
        _lowest.Rescale(priceFactor);
    }
}
