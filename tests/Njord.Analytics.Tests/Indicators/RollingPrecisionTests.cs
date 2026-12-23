using Njord.Analytics.Indicators;

namespace Njord.Analytics.Tests.Indicators;

/// <summary>
/// Indicators correct running sums instead of computing them again. Over a long and difficult series, their values must
/// stay those of a full computation.
/// </summary>
public sealed class RollingPrecisionTests
{
    private const int SeriesLength = 50_000;

    [Theory]
    [InlineData(3)]
    [InlineData(20)]
    [InlineData(97)]
    public void Long_series_gives_the_values_of_a_full_computation(int length)
    {
        var series = DifficultSeries();
        var average = new Sma(length);
        var weighted = new Wma(length);
        var deviation = new StandardDeviation(length);
        var skewness = new Skewness(length);
        var highest = new Highest(length);
        var lowest = new Lowest(length);
        SeriesIndicator[] indicators = [average, weighted, deviation, skewness, highest, lowest];

        for (var index = 0; index < series.Length; index++)
        {
            foreach (var indicator in indicators)
            {
                indicator.Update(series[index]);
            }

            if (index < length - 1)
            {
                Assert.All(indicators, indicator => Assert.False(indicator.IsReady));
                continue;
            }

            var window = series[(index - length + 1)..(index + 1)];
            AssertClose(FullComputation.Mean(window), average.Value, index);
            AssertClose(FullComputation.WeightedMean(window), weighted.Value, index);
            AssertClose(FullComputation.StandardDeviation(window), deviation.Value, index);
            AssertClose(FullComputation.Skewness(window), skewness.Value, index);
            Assert.Equal(window.Max(), highest.Value);
            Assert.Equal(window.Min(), lowest.Value);
        }
    }

    [Fact]
    public void Aberrant_value_leaves_no_trace_once_it_is_out_of_the_window()
    {
        var deviation = new StandardDeviation(4);
        var score = new ZScore(4);
        foreach (var value in new[] { 0.1, 0.1, 1e9, 0.1, 0.1, 0.1, 0.1 })
        {
            deviation.Update(value);
            score.Update(value);
        }

        Assert.Equal((0d, 0d), (deviation.Value, score.Value));
    }

    [Fact]
    public void Asymmetry_tells_the_side_of_the_largest_gaps()
    {
        Assert.True(SkewnessOf(0d, 0d, 0d, 10d) > 0d);
        Assert.True(SkewnessOf(0d, 0d, 0d, -10d) < 0d);
        Assert.Equal(0d, SkewnessOf(1d, 2d, 3d, 4d), 1e-12);
        Assert.Equal(0d, SkewnessOf(0.1, 0.1, 0.1, 0.1));
    }

    private static double SkewnessOf(params double[] values)
    {
        var skewness = new Skewness(values.Length);
        Array.ForEach(values, skewness.Update);
        return skewness.Value;
    }

    /// <summary>A random walk with aberrant values, stretches where nothing moves, and changes of level.</summary>
    private static double[] DifficultSeries()
    {
        var random = new Random(13);
        var series = new double[SeriesLength];
        var price = 100d;
        for (var index = 0; index < series.Length; index++)
        {
            var isFlat = index % 1_000 >= 800;
            if (!isFlat)
            {
                price += random.NextDouble() - 0.5;
            }

            if (index % 7_000 == 6_999)
            {
                price += 50_000d;
            }

            if (index % 11_000 == 10_999)
            {
                price = 100d;
            }

            var isAberrant = index % 1_300 == 1_299;
            series[index] = isAberrant ? price * 1_000d : price;
        }

        return series;
    }

    /// <summary>The same to nine digits; to nine decimals around zero.</summary>
    private static void AssertClose(double expected, double actual, int index)
    {
        var tolerance = 1e-9 * Math.Max(1d, Math.Abs(expected));
        Assert.True(Math.Abs(expected - actual) <= tolerance, $"At {index}: {actual:R} instead of {expected:R}.");
    }
}
