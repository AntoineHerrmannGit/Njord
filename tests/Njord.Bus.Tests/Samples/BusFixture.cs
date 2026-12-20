using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.InMemory;
using Njord.Domain.Time;

namespace Njord.Bus.Tests.Samples;

/// <summary>An in-memory router and its clients, as if each client were a process.</summary>
internal sealed class BusFixture : IAsyncDisposable
{
    private readonly List<BusClient> _clients = [];

    public BusFixture()
    {
        Hub = new InMemoryBusHub(Clock);
    }

    public ReplayClock Clock { get; } = new(Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc)));

    public ManualTimeProvider Time { get; } = new();

    public InMemoryBusHub Hub { get; }

    public async Task<BusClient> ConnectAsync()
    {
        var client = await BusClient.ConnectAsync(Hub, Clock, Time, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _clients.Add(client);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }
    }
}
