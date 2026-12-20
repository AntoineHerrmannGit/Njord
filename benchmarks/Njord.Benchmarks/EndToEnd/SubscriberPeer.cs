using System.Diagnostics;
using System.Globalization;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>
/// Receives every quote, as a screen would, and measures for each one the time since its publisher sent it; reports
/// the distribution of those latencies and the rate of reception once the expected events arrived.
/// </summary>
internal static class SubscriberPeer
{
    private static readonly TimeSpan _patience = TimeSpan.FromMinutes(2);

    public static async Task<int> RunAsync(string socketPath, int warmUp, int events)
    {
        var latencies = new long[events];
        var received = 0;
        var firstMeasured = 0L;
        var lastMeasured = 0L;
        var allReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lost = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var client = await BenchmarkBus.ConnectAsync(socketPath, CancellationToken.None);
        client.ConnectionStateChanged += (_, change) =>
        {
            if (change.State != BusConnectionState.Connected)
            {
                lost.TrySetResult();
            }
        };
        await using var subscription = client.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), DeliveryMode.EveryMessage, (_, context, _) =>
        {
            var latency = BenchmarkBus.Clock.Now - context.SentAt;
            var measured = received - warmUp;
            received++;
            if (measured < 0)
            {
                return ValueTask.CompletedTask;
            }

            latencies[measured] = latency.Nanoseconds;
            lastMeasured = Stopwatch.GetTimestamp();
            if (measured == 0)
            {
                firstMeasured = lastMeasured;
            }

            if (measured == events - 1)
            {
                allReceived.TrySetResult();
            }

            return ValueTask.CompletedTask;
        });
        await client.FlushAsync(CancellationToken.None);
        Console.WriteLine("ready");

        var outcome = await OutcomeAsync(allReceived.Task, lost.Task);
        var measuredCount = Math.Max(0, Math.Min(received - warmUp, events));
        var seconds = Stopwatch.GetElapsedTime(firstMeasured, lastMeasured).TotalSeconds;
        var distribution = LatencyDistribution.Of(latencies.AsSpan(0, measuredCount));
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"outcome={outcome} received={measuredCount} seconds={seconds:F6} p50={distribution.Median} p90={distribution.P90} "
            + $"p99={distribution.P99} p999={distribution.P999} max={distribution.Maximum} "
            + $"gc={GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)} gcpause={GC.GetTotalPauseDuration().TotalMilliseconds:F1}"));
        return outcome == "complete" ? 0 : 1;
    }

    private static async Task<string> OutcomeAsync(Task allReceived, Task lost)
    {
        try
        {
            var finished = await Task.WhenAny(allReceived, lost).WaitAsync(_patience);
            return finished == allReceived ? "complete" : "disconnected";
        }
        catch (TimeoutException)
        {
            return "timeout";
        }
    }
}
