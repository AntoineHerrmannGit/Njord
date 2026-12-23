using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>
/// The volume of the bars that rise minus that of the bars that fall, since the start. Only its direction matters: its
/// level depends on where it starts.
/// </summary>
public sealed class OnBalanceVolume : Indicator
{
    private double _lastClose = double.NaN;
    private double _balance;

    /// <inheritdoc />
    public override void Update(in Bar bar)
    {
        var close = bar.Close.ToDouble();
        if (close > _lastClose)
        {
            _balance += bar.Volume.ToDouble();
        }
        else if (close < _lastClose)
        {
            _balance -= bar.Volume.ToDouble();
        }

        _lastClose = close;
        Publish(_balance);
    }

    /// <inheritdoc />
    protected override void RescaleHistory(double priceFactor, double volumeFactor)
    {
        _lastClose *= priceFactor;
        _balance *= volumeFactor;
        RescaleValues(volumeFactor);
    }
}
