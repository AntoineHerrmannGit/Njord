using System.Diagnostics;
using System.Globalization;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>
/// Publishes quotes on several instruments, as a market data service would: as fast as it can, or at a steady rate,
/// paced by spinning on the counter so that the events do not leave in bursts.
/// </summary>
internal static class PublisherPeer
{
    public static async Task<int> RunAsync(string socketPath, int events, int eventsPerSecond, int instruments)
    {
        var topics = new BusTopic[instruments];
        for (var instrument = 0; instrument < instruments; instrument++)
        {
            topics[instrument] = new BusTopic($"md.quote.{instrument}");
        }

        await using var client = await BenchmarkBus.ConnectAsync(socketPath, CancellationToken.None);
        var interval = eventsPerSecond > 0 ? Stopwatch.Frequency / eventsPerSecond : 0;
        var started = Stopwatch.GetTimestamp();
        for (var sent = 0; sent < events; sent++)
        {
            if (interval > 0)
            {
                var due = started + sent * interval;
                while (Stopwatch.GetTimestamp() < due)
                {
                    Thread.SpinWait(1);
                }
            }

            var instrument = sent % instruments;
            var bid = Price.FromDecimal(100m + instrument);
            var quote = new QuoteUpdate(
                new InstrumentId(instrument), BenchmarkBus.Clock.Now, bid, Quantity.FromDecimal(100m), bid, Quantity.FromDecimal(100m));
            await client.PublishAsync(topics[instrument], quote, CancellationToken.None);
        }

        await client.FlushAsync(CancellationToken.None);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"outcome=complete sent={events} seconds={Stopwatch.GetElapsedTime(started).TotalSeconds:F6} "
            + $"gc={GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)} gcpause={GC.GetTotalPauseDuration().TotalMilliseconds:F1}"));
        return 0;
    }
}
