using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Sockets;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>What every process of the end-to-end measure shares: the contracts, the clock, and how to connect.</summary>
internal static class BenchmarkBus
{
    public static BusCatalogSet Catalogs { get; } = new([Njord.Contracts.BusContractCatalog.Identity]);

    public static CounterClock Clock { get; } = new();

    public static Task<BusClient> ConnectAsync(string socketPath, CancellationToken cancellationToken)
    {
        var connector = new SocketBusConnector(socketPath, Catalogs, new SocketBusSettings(), TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        return BusClient.ConnectAsync(connector, Clock, TimeProvider.System, NullLogger<BusClient>.Instance, cancellationToken);
    }
}
