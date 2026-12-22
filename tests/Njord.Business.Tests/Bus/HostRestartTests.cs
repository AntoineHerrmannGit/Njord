using System.Threading.Channels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Host;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// The Host may restart (crash, upgrade, a user closing it) while the UI and the other processes keep running: they
/// wait for it and reconnect on their own, with their subscriptions, so the screens resume without any action. While
/// the Host is away, sending fails at once, so that nobody believes a message left.
/// </summary>
public sealed class HostRestartTests : IAsyncDisposable
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 30, 0, DateTimeKind.Utc));
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly SocketBusSettings _fast = new()
    {
        Reconnection = new BusReconnection { InitialDelay = TimeSpan.FromMilliseconds(10), MaximumDelay = TimeSpan.FromMilliseconds(50) },
    };

    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly ReplayClock _clock = new(_morning);
    private readonly List<IHost> _hosts = [];
    private readonly List<BusClient> _processes = [];

    [Fact]
    public async Task Ui_keeps_showing_quotes_once_the_host_restarted()
    {
        // Given the UI showing the quotes of the future, and the market data process, both joined to the Host
        var host = await StartHostAsync();
        var ui = await StartProcessAsync();
        var shown = Channel.CreateUnbounded<QuoteUpdate>();
        ui.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), DeliveryMode.EveryMessage, (quote, _, _) =>
        {
            shown.Writer.TryWrite(quote);
            return ValueTask.CompletedTask;
        });
        await ui.FlushAsync(TestContext.Current.CancellationToken);
        var marketData = await StartProcessAsync();
        var away = new TaskCompletionSource();
        var back = new TaskCompletionSource();
        marketData.ConnectionStateChanged += (_, change) =>
        {
            if (change.State == BusConnectionState.Reconnecting)
            {
                away.TrySetResult();
            }
            else if (change.State == BusConnectionState.Connected)
            {
                back.TrySetResult();
            }
        };

        // When the Host stops: a quote sent meanwhile fails at once
        await host.StopAsync(TestContext.Current.CancellationToken);
        await away.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<BusDisconnectedException>(
            () => marketData.PublishAsync(new BusTopic("md.quote.1842"), Quote(5_000.25m), TestContext.Current.CancellationToken).AsTask());

        // Then once the Host is back, the next quote reaches the screen of the UI
        await StartHostAsync();
        await back.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        await WaitUntilConnectedAsync(ui);
        await marketData.PublishAsync(new BusTopic("md.quote.1842"), Quote(5_000.5m), TestContext.Current.CancellationToken);
        var quote = await shown.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(_patience, TestContext.Current.CancellationToken);
        Assert.Equal(Price.FromDecimal(5_000.5m), quote.Bid);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var process in _processes)
        {
            await process.DisposeAsync();
        }

        foreach (var host in _hosts)
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }

        File.Delete(_socketPath);
    }

    private static QuoteUpdate Quote(decimal bid)
        => new(new InstrumentId(1842), _morning, Price.FromDecimal(bid), Quantity.FromDecimal(10m), Price.FromDecimal(bid + 0.25m), Quantity.FromDecimal(3m));

    /// <summary>The UI reconnects on its own schedule: a flush answered by the Host proves it is back and subscribed.</summary>
    private static async Task WaitUntilConnectedAsync(BusClient process)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        patience.CancelAfter(_patience);
        while (process.ConnectionState != BusConnectionState.Connected)
        {
            await Task.Delay(10, patience.Token);
        }

        await process.FlushAsync(patience.Token);
    }

    private async Task<IHost> StartHostAsync()
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", _socketPath + "-data")]);
        var host = builder.Build();
        _hosts.Add(host);
        await host.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }

    private async Task<BusClient> StartProcessAsync()
    {
        var connector = new SocketBusConnector(_socketPath, HostComposition.Catalogs, _fast, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        var process = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _processes.Add(process);
        return process;
    }
}
