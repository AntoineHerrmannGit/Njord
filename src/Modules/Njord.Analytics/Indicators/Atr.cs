using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>Average true range of Wilder: how much the price moves in a bar, gaps included, in units of price.</summary>
public sealed class Atr : Indicator
{
    private readonly SmoothedAverage _average;
    private double _lastClose = double.NaN;

    /// <summary>Creates the indicator over <paramref name="length"/> bars, 14 as Wilder does.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Atr(int length = 14)
        => _average = SmoothedAverage.Wilder(CheckLength(length));

    /// <inheritdoc />
    public override void Update(in Bar bar)
    {
        _average.Add(TrueRange.Of(in bar, _lastClose));
        _lastClose = bar.Close.ToDouble();
        if (_average.IsReady)
        {
            Publish(_average.Value);
        }
    }

    /// <inheritdoc />
    protected override void RescaleHistory(double priceFactor, double volumeFactor)
    {
        _average.Rescale(priceFactor);
        _lastClose *= priceFactor;
        RescaleValues(priceFactor);
    }
}
