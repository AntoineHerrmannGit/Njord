using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Host;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// At the open, quotes come in bursts. A screen that stops reading them (frozen window, overloaded machine) must
/// neither slow the market data process nor the strategies, nor fill the memory of the Host: once the quotes waiting
/// for it reach the bound, the Host disconnects it. It will reconnect and catch up; the others never notice.
/// </summary>
public sealed class SlowScreenTests : IAsyncDisposable
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly ReplayClock _clock = new(_morning);
    private readonly List<BusClient> _processes = [];
    private IHost _host = null!;

    [Fact]
    public async Task Frozen_screen_is_disconnected_while_strategies_get_every_quote_of_the_burst()
    {
        // Given a Host whose queues hold 2 000 messages, a screen that freezes once subscribed to the quotes,
        // a strategy reading them, and the market data process
        await StartHostAsync(maximumQueueMessages: 2_000);
        using var screen = await FrozenProcess.JoinThenFreezeAsync(
            _socketPath, HostComposition.Catalogs, new TopicPattern("md.quote.*"), MessageKind.Event, QuoteUpdate.MessageType);
        var strategy = await StartProcessAsync();
        var closing = new TaskCompletionSource<QuoteUpdate>();
        strategy.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), DeliveryMode.EveryMessage, (quote, _, _) =>
        {
            if (quote.Bid == Price.FromDecimal(4_999m))
            {
                closing.TrySetResult(quote);
            }

            return ValueTask.CompletedTask;
        });
        await strategy.FlushAsync(TestContext.Current.CancellationToken);
        var marketData = await StartProcessAsync();

        // When the market data process publishes a burst of 200 000 quotes, then the closing quote
        for (var sent = 1; sent <= 200_000; sent++)
        {
            await marketData.PublishAsync(new BusTopic("md.quote.1842"), Quote(5_000m + (sent % 100)), TestContext.Current.CancellationToken);
            if (sent % 1_000 == 0)
            {
                await marketData.FlushAsync(TestContext.Current.CancellationToken);
            }
        }

        await marketData.PublishAsync(new BusTopic("md.quote.1842"), Quote(4_999m), TestContext.Current.CancellationToken);

        // Then the Host disconnected the frozen screen, while the strategy receives the closing quote and neither it nor
        // the market data process was disconnected
        await screen.WaitUntilDisconnectedAsync();
        await closing.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        Assert.Equal(BusConnectionState.Connected, strategy.ConnectionState);
        Assert.Equal(BusConnectionState.Connected, marketData.ConnectionState);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var process in _processes)
        {
            await process.DisposeAsync();
        }

        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        File.Delete(_socketPath);
    }

    private static QuoteUpdate Quote(decimal bid)
        => new(new InstrumentId(1842), _morning, Price.FromDecimal(bid), Quantity.FromDecimal(10m), Price.FromDecimal(bid + 0.25m), Quantity.FromDecimal(3m));

    private async Task StartHostAsync(int maximumQueueMessages)
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", _socketPath + "-data"),
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:MaximumQueueMessages", maximumQueueMessages.ToString(System.Globalization.CultureInfo.InvariantCulture))]);
        _host = builder.Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);
    }

    private async Task<BusClient> StartProcessAsync()
    {
        var connector = new SocketBusConnector(_socketPath, HostComposition.Catalogs, SocketBusSettings.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        var process = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _processes.Add(process);
        return process;
    }
}
