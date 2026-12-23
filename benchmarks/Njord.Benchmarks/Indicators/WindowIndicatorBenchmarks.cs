using BenchmarkDotNet.Attributes;
using Njord.Analytics.Indicators;

namespace Njord.Benchmarks.Indicators;

/// <summary>
/// Cost of an update of the indicators that look at the last values, for a short and a long window: it must not depend
/// on the length.
/// </summary>
[MemoryDiagnoser]
public class WindowIndicatorBenchmarks
{
    private const int Updates = 10_000;

    private readonly double[] _values = new double[Updates];
    private SeriesIndicator _average = null!;
    private SeriesIndicator _weighted = null!;
    private SeriesIndicator _deviation = null!;
    private SeriesIndicator _highest = null!;

    /// <summary>Number of values the indicators look at.</summary>
    [Params(20, 200)]
    public int Length { get; set; }

    /// <summary>Draws a random walk, always the same, and creates the indicators.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(13);
        var price = 100d;
        for (var index = 0; index < Updates; index++)
        {
            price += random.NextDouble() - 0.5;
            _values[index] = price;
        }

        _average = new Sma(Length);
        _weighted = new Wma(Length);
        _deviation = new StandardDeviation(Length);
        _highest = new Highest(Length);
    }

    /// <summary>Simple moving average.</summary>
    [Benchmark(OperationsPerInvoke = Updates)]
    public double Average()
        => UpdateAll(_average);

    /// <summary>Weighted moving average.</summary>
    [Benchmark(OperationsPerInvoke = Updates)]
    public double WeightedAverage()
        => UpdateAll(_weighted);

    /// <summary>Standard deviation.</summary>
    [Benchmark(OperationsPerInvoke = Updates)]
    public double Deviation()
        => UpdateAll(_deviation);

    /// <summary>Highest value.</summary>
    [Benchmark(OperationsPerInvoke = Updates)]
    public double Maximum()
        => UpdateAll(_highest);

    private double UpdateAll(SeriesIndicator indicator)
    {
        foreach (var value in _values)
        {
            indicator.Update(value);
        }

        return indicator.Value;
    }
}
