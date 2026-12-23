using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>
/// An indicator of a series of numbers: one input of the bars, the close unless told otherwise, or anything else given
/// to <see cref="Update(double)"/>, such as the value of another indicator.
/// </summary>
public abstract class SeriesIndicator : Indicator
{
    /// <summary>What it reads in a bar.</summary>
    public BarInput Input { get; init; }

    /// <summary>
    /// Adds a number. One that is not finite is ignored: an indicator fed by another one waits until it is ready.
    /// </summary>
    public void Update(double value)
    {
        if (double.IsFinite(value))
        {
            Add(value);
        }
    }

    /// <inheritdoc />
    public sealed override void Update(in Bar bar)
        => Update(Read(in bar));

    /// <summary>Adds a finite number.</summary>
    protected abstract void Add(double value);

    /// <summary>Restates the numbers received, all multiplied by <paramref name="factor"/>, and the results that follow them.</summary>
    protected abstract void RescaleSeries(double factor);

    /// <inheritdoc />
    protected sealed override void RescaleHistory(double priceFactor, double volumeFactor)
        => RescaleSeries(Input == BarInput.Volume ? volumeFactor : priceFactor);

    private double Read(in Bar bar)
        => Input switch
        {
            BarInput.Close => bar.Close.ToDouble(),
            BarInput.Open => bar.Open.ToDouble(),
            BarInput.High => bar.High.ToDouble(),
            BarInput.Low => bar.Low.ToDouble(),
            BarInput.Middle => (bar.High.ToDouble() + bar.Low.ToDouble()) / 2d,
            BarInput.Typical => (bar.High.ToDouble() + bar.Low.ToDouble() + bar.Close.ToDouble()) / 3d,
            BarInput.Volume => bar.Volume.ToDouble(),
            _ => throw new InvalidOperationException($"{Input} is not an input of a bar."),
        };
}
