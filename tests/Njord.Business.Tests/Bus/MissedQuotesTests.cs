using System.Collections.Concurrent;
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
using Njord.Platform.Time;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// A strategy follows the quotes of an instrument. When its link to the Host breaks for a moment, it must not trade on
/// a book that silently skipped quotes: once reconnected, it gets back every quote it missed, in order; and when the
/// outage lasted longer than the Host keeps quotes, it is told so before the next quote, to reload a snapshot of the
/// book instead.
/// </summary>
public sealed class MissedQuotesTests : IAsyncDisposable
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly BusTopic _quotes1842 = new("md.quote.1842");
    private static readonly SocketBusSettings _fastReconnection = new()
    {
        Reconnection = new BusReconnection { InitialDelay = TimeSpan.FromMilliseconds(10), MaximumDelay = TimeSpan.FromMilliseconds(50) },
    };

    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    /// <summary>The clock of the processes: the Host's, as on the desk, so that it can tell what came after a subscription began.</summary>
    private readonly SystemClock _clock = new();
    private readonly List<BusClient> _processes = [];
    private readonly ConcurrentQueue<string> _strategyBook = new();
    private IHost _host = null!;
    private CuttableLink _link = null!;

    [Fact]
    public async Task Strategy_cut_off_for_a_moment_gets_back_every_quote_in_order()
    {
        // Given a strategy following 1842 through a link that will break, and the market data process
        await StartHostAsync(replayEventsPerTopic: 1_000);
        var strategy = await StartStrategyAsync();
        var marketData = await StartProcessAsync(_socketPath);
        await PublishQuotesAsync(marketData, from: 1, to: 10);
        await WaitForBookAsync(10);

        // When the link breaks while 200 quotes are published, then comes back
        await CutAsync(strategy, whileCut: () => PublishQuotesAsync(marketData, from: 11, to: 210));
        await PublishQuotesAsync(marketData, from: 211, to: 211);

        // Then the strategy saw the 211 quotes, in order, and no gap
        await WaitForBookAsync(211);
        Assert.Equal(Enumerable.Range(1, 211).Select(bid => $"bid {bid}"), _strategyBook);
    }

    [Fact]
    public async Task Strategy_cut_off_longer_than_the_host_keeps_quotes_is_told_before_the_next_quote()
    {
        // Given a Host keeping 50 quotes per instrument, and the strategy
        await StartHostAsync(replayEventsPerTopic: 50);
        var strategy = await StartStrategyAsync();
        var marketData = await StartProcessAsync(_socketPath);
        await PublishQuotesAsync(marketData, from: 1, to: 10);
        await WaitForBookAsync(10);

        // When 200 quotes are published while its link is broken
        await CutAsync(strategy, whileCut: () => PublishQuotesAsync(marketData, from: 11, to: 210));

        // Then it is told that 11 to 160 are gone, and reloads the book, before the 50 quotes the Host still had
        await WaitForBookAsync(10 + 1 + 50);
        var book = _strategyBook.ToList();
        Assert.Equal("snapshot after missing 11-160", book[10]);
        Assert.Equal(Enumerable.Range(161, 50).Select(bid => $"bid {bid}"), book.Skip(11));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var process in _processes)
        {
            await process.DisposeAsync();
        }

        await _link.DisposeAsync();
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        File.Delete(_socketPath);
    }

    private async Task StartHostAsync(int replayEventsPerTopic)
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", _socketPath + "-data"),
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:ReplayMaximumEventsPerTopic", replayEventsPerTopic.ToString(System.Globalization.CultureInfo.InvariantCulture))]);
        _host = builder.Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);
        _link = new CuttableLink(_socketPath);
        _link.Start();
    }

    /// <summary>The strategy keeps its book: each quote, and each snapshot it reloads after a gap.</summary>
    private async Task<BusClient> StartStrategyAsync()
    {
        var strategy = await StartProcessAsync(_link.SocketPath);
        var options = new SubscriptionOptions
        {
            OnGap = (gap, _) =>
            {
                _strategyBook.Enqueue($"snapshot after missing {gap.FirstMissing}-{gap.LastMissing}");
                return ValueTask.CompletedTask;
            },
        };
        strategy.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), options, (quote, _, _) =>
        {
            _strategyBook.Enqueue($"bid {quote.Bid.ToDecimal():0}");
            return ValueTask.CompletedTask;
        });
        await strategy.FlushAsync(TestContext.Current.CancellationToken);
        return strategy;
    }

    private async Task<BusClient> StartProcessAsync(string socketPath)
    {
        var connector = new SocketBusConnector(socketPath, HostComposition.Catalogs, _fastReconnection, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        var process = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _processes.Add(process);
        return process;
    }

    private async Task CutAsync(BusClient strategy, Func<Task> whileCut)
    {
        var lost = StateAsync(strategy, BusConnectionState.Reconnecting);
        var reconnected = StateAsync(strategy, BusConnectionState.Connected);
        _link.Cut();
        await lost;
        await whileCut();
        _link.Restore();
        await reconnected;
    }

    private static async Task PublishQuotesAsync(BusClient marketData, int from, int to)
    {
        for (var bid = from; bid <= to; bid++)
        {
            var quote = new QuoteUpdate(
                new InstrumentId(1842), _morning, Price.FromDecimal(bid), Quantity.FromDecimal(10m), Price.FromDecimal(bid + 0.25m), Quantity.FromDecimal(3m));
            await marketData.PublishAsync(_quotes1842, quote, TestContext.Current.CancellationToken);
        }

        await marketData.FlushAsync(TestContext.Current.CancellationToken);
    }

    private async Task WaitForBookAsync(int count)
    {
        var deadline = DateTime.UtcNow + _patience;
        while (_strategyBook.Count < count)
        {
            Assert.True(DateTime.UtcNow < deadline, $"The book holds {_strategyBook.Count} of {count} lines: {string.Join(", ", _strategyBook)}.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private static Task StateAsync(BusClient process, BusConnectionState state)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.ConnectionStateChanged += (_, change) =>
        {
            if (change.State == state)
            {
                reached.TrySetResult();
            }
        };
        return reached.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
    }
}
