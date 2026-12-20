using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Sockets;
using Njord.Domain.Time;

namespace Njord.Bus.Tests.Samples;

/// <summary>A router on a real Unix socket in the temporary folder, and its clients, as if each client were a process.</summary>
internal sealed class SocketBusFixture : IAsyncDisposable
{
    private readonly List<BusClient> _clients = [];

    public SocketBusFixture()
    {
        Router = new SocketBusRouter(SocketPath, Catalogs, BusLiveness.Default, Clock, Time, NullLogger<SocketBusRouter>.Instance);
    }

    public ReplayClock Clock { get; } = new(Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc)));

    public string SocketPath { get; } = NewSocketPath();

    /// <summary>Paces the heartbeats of the router and of the clients: they never fire unless a test advances it.</summary>
    public ManualTimeProvider Time { get; } = new();

    /// <summary>The contracts of these tests: their sample messages, and the bus protocol.</summary>
    public BusCatalogSet Catalogs { get; } = new([BusContractCatalog.Identity]);

    public SocketBusRouter Router { get; }

    /// <summary>A short socket path of its own, so that tests running in parallel never share a router.</summary>
    public static string NewSocketPath()
        => Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");

    public Task StartAsync()
        => Router.StartAsync(TestContext.Current.CancellationToken);

    public async Task<BusClient> ConnectAsync()
    {
        var connector = new SocketBusConnector(SocketPath, Catalogs, BusLiveness.Default, BusReconnection.Default, Time, NullLogger<SocketBusConnector>.Instance);
        var client = await BusClient.ConnectAsync(connector, Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _clients.Add(client);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        await Router.DisposeAsync();
        File.Delete(SocketPath);
    }
}
