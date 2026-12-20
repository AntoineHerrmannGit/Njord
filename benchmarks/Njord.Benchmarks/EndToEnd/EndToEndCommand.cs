using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Sockets;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>
/// The end-to-end measure: this process runs the router, as the Host does, and starts a subscriber and a publisher,
/// each in a process of its own, connected over the Unix socket. Reports, for each scenario, the rate the subscriber
/// received the events at, and the latency from publishing an event to its handler. <c>--quick</c> runs a few
/// events only, to check that the measure still works.
/// </summary>
internal static class EndToEndCommand
{
    public const string Name = "e2e";

    private static readonly TimeSpan _patience = TimeSpan.FromMinutes(3);

    private static readonly EndToEndScenario[] _full =
    [
        new("Throughput, as fast as possible", 100_000, 1_000_000, 0, 100),
        new("Latency at 10 000 events/s", 10_000, 100_000, 10_000, 100),
        new("Latency at 100 000 events/s", 100_000, 1_000_000, 100_000, 100),
    ];

    private static readonly EndToEndScenario[] _quick =
    [
        new("Throughput, as fast as possible", 2_000, 20_000, 0, 100),
        new("Latency at 10 000 events/s", 1_000, 5_000, 10_000, 100),
        new("Latency at 100 000 events/s", 5_000, 20_000, 100_000, 100),
    ];

    public static async Task<int> RunAsync(string[] args)
    {
        var scenarios = args.Contains("--quick") ? _quick : _full;
        var failures = 0;
        Console.WriteLine("| Scenario | Outcome | Events | Received per second | p50 | p90 | p99 | p99.9 | Max | GC pauses: publisher, router, subscriber |");
        Console.WriteLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---|");
        foreach (var scenario in scenarios)
        {
            var isComplete = await RunAsync(scenario);
            if (!isComplete)
            {
                failures++;
            }
        }

        Console.WriteLine("Latencies in microseconds, from publishing an event to its handler, between two processes through the router.");
        Console.WriteLine("GC pauses: collections of generations 0/1/2, and their total pause in milliseconds, for each process.");
        return failures == 0 ? 0 : 1;
    }

    private static async Task<bool> RunAsync(EndToEndScenario scenario)
    {
        var socketPath = Path.Combine(Path.GetTempPath(), $"njord-bench-{Guid.NewGuid():N}"[..20] + ".sock");
        var router = new SocketBusRouter(
            socketPath, BenchmarkBus.Catalogs, new SocketBusSettings(), BenchmarkBus.Clock, TimeProvider.System, NullLogger<SocketBusRouter>.Instance);
        await using (router)
        {
            await router.StartAsync(CancellationToken.None);
            var routerCollections = Collections.Now();
            var subscriber = PeerProcess.Start([PeerCommand.Subscribe, socketPath, Text(scenario.WarmUp), Text(scenario.Events)]);
            await using (subscriber)
            {
                var ready = await subscriber.ReadLineAsync(_patience);
                if (ready != "ready")
                {
                    Console.WriteLine($"| {scenario.Name} | subscriber not ready: {Flatten(subscriber.Errors)} | | | | | | | |");
                    return false;
                }

                var publisher = PeerProcess.Start(
                    [PeerCommand.Publish, socketPath, Text(scenario.WarmUp + scenario.Events), Text(scenario.EventsPerSecond), Text(scenario.Instruments)]);
                await using (publisher)
                {
                    var line = await subscriber.ReadLineAsync(_patience);
                    var report = PeerReport.Parse(line ?? "outcome=no-report");
                    var routerGc = Collections.Now().Since(routerCollections);
                    var publisherReport = PeerReport.Parse(await publisher.ReadLineAsync(_patience) ?? "outcome=no-report");
                    var rate = report.Number("received") / report.Number("seconds");
                    Console.WriteLine(string.Create(
                        CultureInfo.InvariantCulture,
                        $"| {scenario.Name} | {report.Text("outcome")} | {report.Text("received")} | {rate:N0} | {Micro(report, "p50")} | "
                        + $"{Micro(report, "p90")} | {Micro(report, "p99")} | {Micro(report, "p999")} | {Micro(report, "max")} | "
                        + $"{Gc(publisherReport)}, {routerGc}, {Gc(report)} |"));
                    if (!report.IsComplete)
                    {
                        Console.Error.WriteLine(Flatten(subscriber.Errors + publisher.Errors));
                    }

                    return report.IsComplete;
                }
            }
        }
    }

    private static string Gc(PeerReport report)
        => $"{report.Text("gc")} {report.Text("gcpause")} ms";

    private static string Micro(PeerReport report, string key)
        => (report.Number(key) / 1_000).ToString("F1", CultureInfo.InvariantCulture);

    private static string Text(int number)
        => number.ToString(CultureInfo.InvariantCulture);

    private static string Flatten(string errors)
        => errors.ReplaceLineEndings(" ").Trim();
}
