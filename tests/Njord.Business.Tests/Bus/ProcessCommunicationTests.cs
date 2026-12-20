using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// The processes of the desk talk through the router of the Host, over a Unix socket: a quote received by the market
/// data process reaches the display of the UI process unchanged, a process that stops serving is noticed at once
/// instead of leaving its callers waiting, and a worker that stops loses none of the jobs sent to the pool.
/// </summary>
public sealed class ProcessCommunicationTests : IAsyncLifetime
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 30, 0, DateTimeKind.Utc));
    private static readonly InstrumentId _future = new(1842);
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly ReplayClock _clock = new(_morning);
    private readonly BusCatalogSet _catalogs = new([Njord.Contracts.BusContractCatalog.Identity]);
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private SocketBusRouter _host = null!;
    private readonly List<BusClient> _processes = [];

    public async ValueTask InitializeAsync()
    {
        _host = new SocketBusRouter(_socketPath, _catalogs, BusLiveness.Default, _clock, TimeProvider.System, NullLogger<SocketBusRouter>.Instance);
        await _host.StartAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Quote_received_by_market_data_reaches_the_display_of_the_ui_process()
    {
        // Given the UI process showing the quotes of the future, ready
        var ui = await StartProcessAsync();
        var shown = new TaskCompletionSource<QuoteUpdate>();
        ui.Subscribe<QuoteUpdate>(new TopicPattern("md.quote.*"), DeliveryMode.LatestPerTopic, (quote, _, _) =>
        {
            shown.TrySetResult(quote);
            return ValueTask.CompletedTask;
        });
        await ui.FlushAsync(TestContext.Current.CancellationToken);
        var marketData = await StartProcessAsync();

        // When the market data process publishes a quote of 5 000.25 / 5 000.50
        var quote = new QuoteUpdate(_future, _morning, Price.FromDecimal(5_000.25m), Quantity.FromDecimal(10m), Price.FromDecimal(5_000.5m), Quantity.FromDecimal(3m));
        await marketData.PublishAsync(new BusTopic("md.quote.1842"), quote, TestContext.Current.CancellationToken);

        // Then the display shows exactly that quote
        Assert.Equal(quote, await shown.Task.WaitAsync(_patience, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Request_to_a_service_whose_process_stopped_fails_at_once()
    {
        // Given a pricing service whose process then stops
        var pricing = await StartProcessAsync();
        pricing.Respond<QuoteUpdate, QuoteUpdate>(new TopicPattern("pricing.fair-value"), (quote, _, _) => ValueTask.FromResult(quote));
        await pricing.FlushAsync(TestContext.Current.CancellationToken);
        await pricing.DisposeAsync();
        var strategy = await StartProcessAsync();

        // When the strategy asks for a fair value, once the Host noticed the departure
        var question = new QuoteUpdate(_future, _morning, Price.FromDecimal(1m), Quantity.FromDecimal(1m), Price.FromDecimal(2m), Quantity.FromDecimal(1m));
        RequestResult<QuoteUpdate> answer;
        do
        {
            answer = await strategy.RequestAsync<QuoteUpdate, QuoteUpdate>(new BusTopic("pricing.fair-value"), question, _patience, TestContext.Current.CancellationToken);
        }
        while (answer.IsReplied);

        // Then it learns at once that nobody answers, rather than waiting for its timeout
        Assert.Equal(ReplyStatus.NoResponder, answer.Status);
    }

    [Fact]
    public async Task Worker_stopping_during_a_backtest_campaign_loses_no_job()
    {
        // Given a worker in the middle of the first job of a campaign, then a second worker joining the pool
        var busy = new TaskCompletionSource();
        var finish = new TaskCompletionSource();
        var runs = new System.Collections.Concurrent.ConcurrentBag<string>();
        var first = await StartProcessAsync();
        first.Handle<QuoteUpdate>(new TopicPattern("backtest.run"), async (job, _, _) =>
        {
            runs.Add($"first:{job.Instrument.Value}");
            busy.TrySetResult();
            await finish.Task;
            return CommandAcknowledgement.Accepted;
        });
        await first.FlushAsync(TestContext.Current.CancellationToken);
        var campaign = await StartProcessAsync();
        var jobs = new List<Task<RequestResult<CommandAcknowledgement>>> { campaign.SendAsync(new BusTopic("backtest.run"), Job(1), _patience, TestContext.Current.CancellationToken) };
        await busy.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        var second = await StartProcessAsync();
        second.Handle<QuoteUpdate>(new TopicPattern("backtest.run"), (job, _, _) =>
        {
            runs.Add($"second:{job.Instrument.Value}");
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        });
        await second.FlushAsync(TestContext.Current.CancellationToken);

        // When the first worker is stopped while the campaign keeps sending jobs
        var stopping = first.DisposeAsync().AsTask();
        for (var number = 2; number <= 6; number++)
        {
            jobs.Add(campaign.SendAsync(new BusTopic("backtest.run"), Job(number), _patience, TestContext.Current.CancellationToken));
        }

        finish.SetResult();
        await stopping.WaitAsync(_patience, TestContext.Current.CancellationToken);
        var results = await Task.WhenAll(jobs).WaitAsync(_patience, TestContext.Current.CancellationToken);

        // Then every job is acknowledged and run exactly once
        Assert.All(results, result => Assert.True(result.Reply!.IsAccepted));
        Assert.Equal([1, 2, 3, 4, 5, 6], runs.Select(run => int.Parse(run.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture)).Order());
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var process in _processes)
        {
            await process.DisposeAsync();
        }

        await _host.DisposeAsync();
    }

    private static QuoteUpdate Job(int number)
        => new(new InstrumentId(number), _morning, Price.FromDecimal(1m), Quantity.FromDecimal(1m), Price.FromDecimal(2m), Quantity.FromDecimal(1m));

    private async Task<BusClient> StartProcessAsync()
    {
        var connector = new SocketBusConnector(_socketPath, _catalogs, BusLiveness.Default, BusReconnection.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        var process = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _processes.Add(process);
        return process;
    }
}
