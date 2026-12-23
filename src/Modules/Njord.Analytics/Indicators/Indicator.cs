using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>
/// A measure updated bar after bar (ANA-02), the same in a chart and in a strategy. It only knows what it was given, so
/// it never looks ahead, and it allocates nothing once created.
/// </summary>
public abstract class Indicator
{
    /// <summary>The current value; <see cref="double.NaN"/> until <see cref="IsReady"/>, so that no comparison is true before.</summary>
    public double Value { get; private set; } = double.NaN;

    /// <summary>The value before the last update, to detect a crossing; <see cref="double.NaN"/> when there was none.</summary>
    public double Previous { get; private set; } = double.NaN;

    /// <summary>True once it received enough data to have a value.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Adds a bar that is over.</summary>
    public abstract void Update(in Bar bar);

    /// <summary>
    /// Restates what was received so far after a change of capital, so that it compares with the prices to come: a
    /// 4:1 split divides the prices by 4 and multiplies the volumes by 4.
    /// </summary>
    /// <param name="priceFactor">What the past prices are multiplied by, e.g. 0.25.</param>
    /// <param name="volumeFactor">What the past volumes are multiplied by, e.g. 4.</param>
    /// <exception cref="ArgumentOutOfRangeException">A factor is not a positive number.</exception>
    public void Rescale(double priceFactor, double volumeFactor)
    {
        CheckFactor(priceFactor, nameof(priceFactor));
        CheckFactor(volumeFactor, nameof(volumeFactor));
        RescaleHistory(priceFactor, volumeFactor);
    }

    /// <summary>Restates the data and the results kept; see <see cref="Rescale"/>.</summary>
    protected abstract void RescaleHistory(double priceFactor, double volumeFactor);

    /// <summary>Gives the value after an update.</summary>
    protected void Publish(double value)
    {
        Previous = Value;
        Value = value;
        IsReady = true;
    }

    /// <summary>Restates the values already given, for an indicator expressed in prices or in volumes.</summary>
    protected void RescaleValues(double factor)
    {
        Value *= factor;
        Previous *= factor;
    }

    /// <summary>Refuses a length too short to mean anything.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below <paramref name="minimum"/>.</exception>
    protected static int CheckLength(int length, int minimum = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, minimum);
        return length;
    }

    private static void CheckFactor(double factor, string name)
    {
        if (!double.IsFinite(factor) || factor <= 0d)
        {
            throw new ArgumentOutOfRangeException(name, factor, "A factor must be a positive number.");
        }
    }
}
