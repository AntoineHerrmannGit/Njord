using Njord.Domain.MarketData;

namespace Njord.Analytics.Indicators;

/// <summary>The range of a bar, extended to the close before it: the gap between two bars counts as a move.</summary>
internal static class TrueRange
{
    /// <summary>The true range of <paramref name="bar"/>; its own range when <paramref name="previousClose"/> is not a number.</summary>
    public static double Of(in Bar bar, double previousClose)
    {
        var high = bar.High.ToDouble();
        var low = bar.Low.ToDouble();
        return double.IsNaN(previousClose) ? high - low : Math.Max(high, previousClose) - Math.Min(low, previousClose);
    }
}
