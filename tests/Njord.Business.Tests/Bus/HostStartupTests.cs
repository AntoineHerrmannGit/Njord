using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Sockets;
using Njord.Domain.Time;
using Njord.Host;
using Njord.Serialization;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// The Host carries the router of the desk: it runs once per user, and only the processes of the same installation
/// join it. A second launch, as the UI does when it is unsure the Host runs, never disturbs the running one; a process
/// of another version is told exactly which contracts differ.
/// </summary>
public sealed class HostStartupTests : IAsyncDisposable
{
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly List<IHost> _hosts = [];

    [Fact]
    public async Task Second_launch_of_the_host_is_refused_and_the_desk_keeps_working()
    {
        // Given the Host of the desk running
        await LaunchHost().StartAsync(TestContext.Current.CancellationToken);

        // When the Host is launched again
        var again = LaunchHost();
        await Assert.ThrowsAsync<InvalidOperationException>(() => again.StartAsync(TestContext.Current.CancellationToken));

        // Then the processes still join the running Host
        await using var process = await JoinAsync(HostComposition.Catalogs);
        await process.FlushAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Process_of_another_version_is_told_which_contracts_differ()
    {
        // Given the Host of the desk running
        await LaunchHost().StartAsync(TestContext.Current.CancellationToken);

        // When a worker built with another version of the market data contracts joins
        var otherVersion = new BusCatalogSet([new BusCatalogIdentity("Njord.Contracts", Njord.Contracts.BusContractCatalog.Fingerprint ^ 1)]);
        var refusal = await Assert.ThrowsAsync<BusHandshakeException>(() => JoinAsync(otherVersion));

        // Then it is refused, naming the contracts that differ
        Assert.Contains("Njord.Contracts differs", refusal.Message, StringComparison.Ordinal);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }

        File.Delete(_socketPath);
    }

    private IHost LaunchHost()
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", _socketPath + "-data")]);
        var host = builder.Build();
        _hosts.Add(host);
        return host;
    }

    private async Task<BusClient> JoinAsync(BusCatalogSet catalogs)
    {
        var connector = new SocketBusConnector(_socketPath, catalogs, SocketBusSettings.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        return await BusClient.ConnectAsync(connector, new ReplayClock(new Timestamp(1)), TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
