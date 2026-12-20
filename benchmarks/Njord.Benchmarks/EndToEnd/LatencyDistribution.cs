namespace Njord.Benchmarks.EndToEnd;

/// <summary>Percentiles of latencies measured, in nanoseconds.</summary>
internal readonly record struct LatencyDistribution(long Median, long P90, long P99, long P999, long Maximum)
{
    /// <summary>Sorts <paramref name="latencies"/> in place and reads its percentiles; all zero when empty.</summary>
    public static LatencyDistribution Of(Span<long> latencies)
    {
        if (latencies.IsEmpty)
        {
            return default;
        }

        latencies.Sort();
        return new LatencyDistribution(
            At(latencies, 0.50), At(latencies, 0.90), At(latencies, 0.99), At(latencies, 0.999), latencies[^1]);
    }

    private static long At(ReadOnlySpan<long> sorted, double percentile)
        => sorted[(int)Math.Min(sorted.Length - 1, Math.Ceiling(percentile * sorted.Length) - 1)];
}
