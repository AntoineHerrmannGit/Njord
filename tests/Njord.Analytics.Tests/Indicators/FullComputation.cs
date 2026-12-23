namespace Njord.Analytics.Tests.Indicators;

/// <summary>The measures of a window, each computed from all its values: slow, but without any memory of the past.</summary>
internal static class FullComputation
{
    public static double Mean(double[] window)
        => window.Average();

    public static double WeightedMean(double[] window)
        => window.Select((value, index) => value * (index + 1)).Sum() / (window.Length * (window.Length + 1) / 2d);

    public static double StandardDeviation(double[] window)
        => Math.Sqrt(CentralMoment(window, 2));

    public static double Skewness(double[] window)
        => window.Max() == window.Min() ? 0d : CentralMoment(window, 3) / Math.Pow(CentralMoment(window, 2), 1.5);

    private static double CentralMoment(double[] window, int power)
    {
        // Gaps to one of the values are exact when they are close: a mean of large values would be rounded.
        var gaps = window.Select(value => value - window[0]).ToArray();
        var meanGap = gaps.Average();
        return gaps.Average(gap => Math.Pow(gap - meanGap, power));
    }
}
