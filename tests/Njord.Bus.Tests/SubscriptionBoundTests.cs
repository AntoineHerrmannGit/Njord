using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;

namespace Njord.Bus.Tests;

public sealed class SubscriptionBoundTests : IAsyncLifetime
{
    private const int FellBehindEvent = 1011;
    private const int RefusedBusyEvent = 1012;
    private const int DefaultBound = 10_000;
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly BusTopic _quote1842 = new("md.quote.1842");
    private static readonly BusTopic _quote7 = new("md.quote.7");
    private static readonly BusTopic _jobs = new("worker.run");

    private readonly BusFixture _bus = new();
    private readonly RecordingLogger<BusClient> _log = new();
    private readonly List<BusClient> _ownClients = [];

    public ValueTask InitializeAsync()
        => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _ownClients)
        {
            await client.DisposeAsync();
        }

        await _bus.DisposeAsync();
    }

    [Fact]
    public async Task Slow_subscriber_is_told_where_it_could_not_keep_up()
    {
        // Given a subscriber that queues two events at most, busy with the first quote
        var publisher = await _bus.ConnectAsync();
        var subscriber = await ConnectWithLogAsync();
        var busy = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var seen = new Inbox<string>();
        var options = new SubscriptionOptions
        {
            MaximumQueuedMessages = 2,
            OnGap = (gap, _) =>
            {
                seen.Add($"gap {gap.Topic} {gap.FirstMissing}-{gap.LastMissing}");
                return ValueTask.CompletedTask;
            },
        };
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.quote.*"), options, async (price, context, _) =>
        {
            seen.Add($"{context.Topic} {price.Value}");
            if (price.Value == 1)
            {
                busy.SetResult();
                await release.Task;
            }
        });
        await PublishAsync(publisher, _quote1842, 1);
        await busy.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // When the market moves faster than it, then it catches up, then the market moves on
        await PublishAsync(publisher, _quote1842, 2, 3, 4, 5);
        await PublishAsync(publisher, _quote7, 70);
        release.SetResult();
        var beforeTheNext = await seen.NextAsync(5);
        await PublishAsync(publisher, _quote1842, 6);

        // Then it handles what it kept, is told of the quotes set aside, by instrument, then gets the next one
        Assert.Equal(["md.quote.1842 1", "md.quote.1842 2", "md.quote.1842 3"], beforeTheNext.Take(3));
        Assert.Equal(["gap md.quote.1842 4-5", "gap md.quote.7 1-1"], beforeTheNext.Skip(3).Order());
        Assert.Equal("md.quote.1842 6", await seen.NextAsync());
        Assert.Single(_log.MessagesOf(FellBehindEvent));
    }

    [Fact]
    public async Task Command_beyond_the_bound_of_its_handler_is_answered_busy_at_once()
    {
        // Given a worker busy with a job, and as many jobs waiting as its queue holds
        var sender = await _bus.ConnectAsync();
        var worker = await ConnectWithLogAsync();
        var busy = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var executed = 0;
        worker.Handle<RunJob>(new TopicPattern("worker.run"), async (_, _, _) =>
        {
            if (Interlocked.Increment(ref executed) == 1)
            {
                busy.SetResult();
                await release.Task;
            }

            return CommandAcknowledgement.Accepted;
        });
        var first = Send(sender);
        await busy.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        var waiting = Enumerable.Range(0, DefaultBound).Select(_ => Send(sender)).ToList();

        // When one more job is sent
        RequestResult<CommandAcknowledgement> refused;
        try
        {
            refused = await Send(sender).WaitAsync(_patience, TestContext.Current.CancellationToken);
        }
        finally
        {
            // Free the worker even when the test fails, or stopping its client would wait for it forever.
            release.TrySetResult();
        }

        // Then it is refused at once, never handled, and the jobs waiting are all done once the worker is free
        Assert.Equal(ReplyStatus.Busy, refused.Status);
        var done = await Task.WhenAll(waiting.Append(first)).WaitAsync(_patience, TestContext.Current.CancellationToken);
        Assert.All(done, result => Assert.Equal(ReplyStatus.Replied, result.Status));
        Assert.Equal(DefaultBound + 1, executed);
        Assert.Single(_log.MessagesOf(RefusedBusyEvent));
    }

    [Fact]
    public async Task Bound_of_a_subscription_must_be_positive()
    {
        // Given
        var subscriber = await _bus.ConnectAsync();
        var options = new SubscriptionOptions { MaximumQueuedMessages = 0 };

        // Then
        Assert.Throws<ArgumentException>(
            () => subscriber.Subscribe<PriceChanged>(new TopicPattern("md.quote.*"), options, (_, _, _) => ValueTask.CompletedTask));
    }

    private async Task<BusClient> ConnectWithLogAsync()
    {
        var client = await BusClient.ConnectAsync(_bus.Hub, _bus.Clock, _bus.Time, _log, TestContext.Current.CancellationToken);
        _ownClients.Add(client);
        return client;
    }

    private static async Task PublishAsync(BusClient publisher, BusTopic topic, params int[] values)
    {
        foreach (var value in values)
        {
            await publisher.PublishAsync(topic, new PriceChanged(value), CancellationToken.None);
        }
    }

    private static Task<RequestResult<CommandAcknowledgement>> Send(BusClient sender)
        => sender.SendAsync(_jobs, new RunJob("backtest"), TimeSpan.FromMinutes(1), CancellationToken.None);
}
