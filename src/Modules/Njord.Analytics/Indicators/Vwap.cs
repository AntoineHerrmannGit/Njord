using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>
/// Average price weighted by the volume since the start, or since <see cref="Restart"/>, usually called at the opening
/// of the market. Each bar counts at the average of its high, low and close.
/// </summary>
public sealed class Vwap : Indicator
{
    private double _amount;
    private double _volume;

    /// <summary>Forgets what was traded so far; the last value stays until the next bar.</summary>
    public void Restart()
    {
        _amount = 0d;
        _volume = 0d;
    }

    /// <inheritdoc />
    public override void Update(in Bar bar)
    {
        var volume = bar.Volume.ToDouble();
        _amount += volume * (bar.High.ToDouble() + bar.Low.ToDouble() + bar.Close.ToDouble()) / 3d;
        _volume += volume;
        if (_volume > 0d)
        {
            Publish(_amount / _volume);
        }
    }

    /// <inheritdoc />
    protected override void RescaleHistory(double priceFactor, double volumeFactor)
    {
        _amount *= priceFactor * volumeFactor;
        _volume *= volumeFactor;
        RescaleValues(priceFactor);
    }
}
