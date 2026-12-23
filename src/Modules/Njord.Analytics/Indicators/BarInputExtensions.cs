using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>Reads a <see cref="BarInput"/> in a bar.</summary>
public static class BarInputExtensions
{
    /// <summary>The number <paramref name="input"/> designates in <paramref name="bar"/>.</summary>
    public static double ReadFrom(this BarInput input, in Bar bar)
        => input switch
        {
            BarInput.Close => bar.Close.ToDouble(),
            BarInput.Open => bar.Open.ToDouble(),
            BarInput.High => bar.High.ToDouble(),
            BarInput.Low => bar.Low.ToDouble(),
            BarInput.Middle => (bar.High.ToDouble() + bar.Low.ToDouble()) / 2d,
            BarInput.Typical => (bar.High.ToDouble() + bar.Low.ToDouble() + bar.Close.ToDouble()) / 3d,
            BarInput.Volume => bar.Volume.ToDouble(),
            _ => throw new InvalidOperationException($"{input} is not an input of a bar."),
        };
}
