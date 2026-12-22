using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Domain.Time;

namespace Njord.Host.Tests;

public sealed class HostTests : IAsyncDisposable
{
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly List<IHost> _hosts = [];

    #region Bus router

    [Fact]
    public async Task Started_host_lets_processes_join_the_bus()
    {
        // Given a running Host
        await StartHostAsync();

        // When a process with the contracts of the installation connects
        await using var process = await ConnectAsync(HostComposition.Catalogs);

        // Then it talks to the router
        await process.FlushAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Stopped_host_disconnects_the_processes_and_removes_its_socket()
    {
        // Given a running Host with a connected process
        var host = await StartHostAsync();
        await using var process = await ConnectAsync(HostComposition.Catalogs);

        // When the Host stops
        await host.StopAsync(TestContext.Current.CancellationToken);

        // Then the socket is gone and the process learns it
        Assert.False(File.Exists(_socketPath));
        await Assert.ThrowsAsync<BusDisconnectedException>(() => process.FlushAsync(TestContext.Current.CancellationToken).AsTask());
    }

    [Fact]
    public async Task Second_host_on_the_same_socket_fails_to_start_and_the_first_keeps_running()
    {
        // Given a running Host
        await StartHostAsync();

        // When a second Host starts on the same socket
        var second = CreateHost();
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.StartAsync(TestContext.Current.CancellationToken));

        // Then the first one still serves the processes
        await using var process = await ConnectAsync(HostComposition.Catalogs);
        await process.FlushAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Process_of_another_installation_is_refused()
    {
        // Given a running Host
        await StartHostAsync();

        // When a process declares only the bus protocol, not the contracts of the installation
        var refusal = await Assert.ThrowsAsync<BusHandshakeException>(() => ConnectAsync(new BusCatalogSet([])));

        // Then
        Assert.Contains("Njord.Contracts is missing in the process", refusal.Message, StringComparison.Ordinal);
    }

    #endregion

    #region Composition

    [Fact]
    public void Socket_path_defaults_to_the_local_data_folder_of_the_application()
    {
        // Given a Host without socket path in its configuration
        using var host = HostComposition.CreateBuilder([]).Build();

        // When
        var router = host.Services.GetRequiredService<SocketBusRouter>();

        // Then
        Assert.Equal(BusSocketPath.Default, router.SocketPath);
    }

    [Fact]
    public void Liveness_of_the_bus_comes_from_the_configuration_with_defaults_for_the_rest()
    {
        // Given a Host whose configuration only changes the delay after which a process is dead
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([new KeyValuePair<string, string?>($"{HostComposition.BusSection}:DeadAfter", "00:02:00")]);
        using var host = builder.Build();

        // When
        var liveness = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<BusOptions>>().Value.ToSettings().Liveness;

        // Then
        Assert.Equal(TimeSpan.FromMinutes(2), liveness.DeadAfter);
        Assert.Equal(BusLiveness.Default.HeartbeatInterval, liveness.HeartbeatInterval);
        Assert.Equal(BusLiveness.Default.HandshakeTimeout, liveness.HandshakeTimeout);
    }

    [Fact]
    public void Bounds_of_the_send_queues_come_from_the_configuration_with_defaults_for_the_rest()
    {
        // Given a Host whose configuration only bounds the queues to 5 000 messages
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([new KeyValuePair<string, string?>($"{HostComposition.BusSection}:MaximumQueueMessages", "5000")]);
        using var host = builder.Build();

        // When
        var limits = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<BusOptions>>().Value.ToSettings().QueueLimits;

        // Then
        Assert.Equal(5_000, limits.MaximumMessages);
        Assert.Equal(BusQueueLimits.Default.MaximumBytes, limits.MaximumBytes);
    }

    [Fact]
    public void Bounds_of_the_replay_buffer_come_from_the_configuration_with_defaults_for_the_rest()
    {
        // Given a Host whose configuration only keeps quotes two minutes
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([new KeyValuePair<string, string?>($"{HostComposition.BusSection}:ReplayMaximumAge", "00:02:00")]);
        using var host = builder.Build();

        // When
        var replay = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<BusOptions>>().Value.ToSettings().Replay;

        // Then
        Assert.Equal(TimeSpan.FromMinutes(2), replay.MaximumAge);
        Assert.Equal(BusReplayLimits.Default.MaximumEventsPerTopic, replay.MaximumEventsPerTopic);
        Assert.Equal(BusReplayLimits.Default.MaximumBytes, replay.MaximumBytes);
    }

    [Fact]
    public void Inconsistent_liveness_in_the_configuration_stops_the_host_at_start()
    {
        // Given a Host whose processes would be dead before two heartbeats
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:DeadAfter", "00:00:06")]);
        using var host = builder.Build();

        // Then
        Assert.Throws<ArgumentException>(() => host.Services.GetRequiredService<SocketBusRouter>());
    }

    [Fact]
    public async Task Services_of_the_host_reach_the_router_without_the_socket()
    {
        // Given a running Host, and a process answering requests over the socket
        var host = await StartHostAsync();
        await using var process = await ConnectAsync(HostComposition.Catalogs);
        process.Respond<Njord.Contracts.MarketData.QuoteUpdate, Njord.Contracts.MarketData.QuoteUpdate>(
            new Bus.Topics.TopicPattern("pricing.echo"), (quote, _, _) => ValueTask.FromResult(quote));
        await process.FlushAsync(TestContext.Current.CancellationToken);

        // When a service of the Host asks through the connector the Host provides
        var connector = host.Services.GetRequiredService<IBusConnector>();
        await using var service = await BusClient.ConnectAsync(
            connector, host.Services.GetRequiredService<IClock>(), TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        var quote = new Njord.Contracts.MarketData.QuoteUpdate(
            new Domain.Instruments.InstrumentId(1842), new Timestamp(1), Domain.Numerics.Price.FromDecimal(1m),
            Domain.Numerics.Quantity.FromDecimal(1m), Domain.Numerics.Price.FromDecimal(2m), Domain.Numerics.Quantity.FromDecimal(1m));
        var answer = await service.RequestAsync<Njord.Contracts.MarketData.QuoteUpdate, Njord.Contracts.MarketData.QuoteUpdate>(
            new Bus.Topics.BusTopic("pricing.echo"), quote, TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(quote, answer.Reply);
    }

    #endregion

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }

        File.Delete(_socketPath);
    }

    private IHost CreateHost()
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", _socketPath + "-data")]);
        var host = builder.Build();
        _hosts.Add(host);
        return host;
    }

    private async Task<IHost> StartHostAsync()
    {
        var host = CreateHost();
        await host.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }

    private async Task<BusClient> ConnectAsync(BusCatalogSet catalogs)
    {
        var connector = new SocketBusConnector(_socketPath, catalogs, SocketBusSettings.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        return await BusClient.ConnectAsync(connector, new ReplayClock(new Timestamp(1)), TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
