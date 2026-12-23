using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>
/// Average directional index of Wilder: how strong the trend is, from 0 to 100, whatever its direction. Usually read as
/// a trend above 25. <see cref="Up"/> and <see cref="Down"/> tell the direction.
/// </summary>
public sealed class Adx : Indicator
{
    private readonly SmoothedAverage _upMoves;
    private readonly SmoothedAverage _downMoves;
    private readonly SmoothedAverage _ranges;
    private readonly SmoothedAverage _index;
    private double _lastHigh = double.NaN;
    private double _lastLow = double.NaN;
    private double _lastClose = double.NaN;

    /// <summary>Creates the indicator over <paramref name="length"/> bars, 14 as Wilder does. It is ready after twice as many.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
    public Adx(int length = 14)
    {
        _upMoves = SmoothedAverage.Wilder(CheckLength(length));
        _downMoves = SmoothedAverage.Wilder(length);
        _ranges = SmoothedAverage.Wilder(length);
        _index = SmoothedAverage.Wilder(length);
    }

    /// <summary>Strength of the rises (+DI), from 0 to 100; <see cref="double.NaN"/> until known, before the value.</summary>
    public double Up
        => PartOfRange(_upMoves);

    /// <summary>Strength of the falls (-DI), from 0 to 100; <see cref="double.NaN"/> until known, before the value.</summary>
    public double Down
        => PartOfRange(_downMoves);

    /// <inheritdoc />
    public override void Update(in Bar bar)
    {
        var high = bar.High.ToDouble();
        var low = bar.Low.ToDouble();
        var hasPrevious = !double.IsNaN(_lastClose);
        if (hasPrevious)
        {
            AddMoves(high - _lastHigh, _lastLow - low);
            _ranges.Add(TrueRange.Of(in bar, _lastClose));
        }

        _lastHigh = high;
        _lastLow = low;
        _lastClose = bar.Close.ToDouble();
        if (!_ranges.IsReady)
        {
            return;
        }

        var sum = Up + Down;
        _index.Add(sum == 0d ? 0d : 100d * Math.Abs(Up - Down) / sum);
        if (_index.IsReady)
        {
            Publish(_index.Value);
        }
    }

    /// <summary>Only the larger of the two moves counts, and only when it leaves the range of the bar before.</summary>
    private void AddMoves(double up, double down)
    {
        _upMoves.Add(up > down && up > 0d ? up : 0d);
        _downMoves.Add(down > up && down > 0d ? down : 0d);
    }

    /// <summary>Zero when the price did not move at all.</summary>
    private double PartOfRange(SmoothedAverage moves)
        => _ranges.Value == 0d ? 0d : 100d * moves.Value / _ranges.Value;

    /// <inheritdoc />
    protected override void RescaleHistory(double priceFactor, double volumeFactor)
    {
        _upMoves.Rescale(priceFactor);
        _downMoves.Rescale(priceFactor);
        _ranges.Rescale(priceFactor);
        _lastHigh *= priceFactor;
        _lastLow *= priceFactor;
        _lastClose *= priceFactor;
    }
}
