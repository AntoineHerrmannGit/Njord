using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Analytics.Indicators;

/// <summary>
/// Average price over time since the start, or since <see cref="Restart"/>, usually called at the opening of the market:
/// every instant counts the same, whatever was traded. A bar counts for its length, at the average of its high, low and
/// close; while no bar comes because nothing is traded, the last close still counts.
/// </summary>
public sealed class Twap : Indicator
{
    /// <summary>Sum of the prices, each multiplied by the time it lasted.</summary>
    private double _priceTime;
    private double _time;
    private double _lastClose;
    private Timestamp? _lastEnd;

    /// <summary>
    /// Forgets the prices so far, and does not count the time until the next bar; the last value stays until then.
    /// </summary>
    public void Restart()
    {
        _priceTime = 0d;
        _time = 0d;
        _lastEnd = null;
    }

    /// <inheritdoc />
    public override void Update(in Bar bar)
    {
        if (_lastEnd is not null && bar.Start > _lastEnd.Value)
        {
            Count(_lastClose, bar.Start - _lastEnd.Value);
        }

        Count((bar.High.ToDouble() + bar.Low.ToDouble() + bar.Close.ToDouble()) / 3d, bar.Period.Length);
        _lastClose = bar.Close.ToDouble();
        _lastEnd = bar.End;
        Publish(_priceTime / _time);
    }

    /// <inheritdoc />
    protected override void RescaleHistory(double priceFactor, double volumeFactor)
    {
        _priceTime *= priceFactor;
        _lastClose *= priceFactor;
        RescaleValues(priceFactor);
    }

    private void Count(double price, TimeSpanNs duration)
    {
        _priceTime += price * duration.Nanoseconds;
        _time += duration.Nanoseconds;
    }
}
