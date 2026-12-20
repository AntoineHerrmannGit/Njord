using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;

namespace Njord.Bus.Tests;

/// <summary>
/// Stopping a client loses nothing already routed to it: Unsubscribe, Flush, Close (drain the queues), Disconnect.
/// </summary>
public sealed class GracefulShutdownTests : IAsyncDisposable
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _drainTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly BusTopic _square = new("math.square");
    private static readonly BusTopic _jobs = new("worker.run");

    private readonly BusFixture _bus = new();

    [Fact]
    public async Task Stopping_worker_receives_no_new_command_and_finishes_the_one_in_progress()
    {
        // Given two workers, the first one busy with a command
        var busy = new TaskCompletionSource();
        var finish = new TaskCompletionSource();
        var firstRuns = new Inbox<string>();
        var first = await _bus.ConnectAsync();
        first.Handle<RunJob>(new TopicPattern("worker.run"), async (job, _, _) =>
        {
            firstRuns.Add(job.Name);
            busy.TrySetResult();
            await finish.Task;
            return CommandAcknowledgement.Accepted;
        });
        var secondRuns = new Inbox<string>();
        var second = await _bus.ConnectAsync();
        second.Handle<RunJob>(new TopicPattern("worker.run"), (job, _, _) =>
        {
            secondRuns.Add(job.Name);
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        });
        var sender = await _bus.ConnectAsync();
        var inProgress = sender.SendAsync(_jobs, new RunJob("in-progress"), _timeout, CancellationToken.None);
        await busy.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // When the first worker stops, and four more jobs are sent meanwhile
        var stopping = first.DisposeAsync().AsTask();
        var later = new List<Task<RequestResult<CommandAcknowledgement>>>();
        foreach (var name in new[] { "a", "b", "c", "d" })
        {
            later.Add(sender.SendAsync(_jobs, new RunJob(name), _timeout, CancellationToken.None));
        }

        finish.SetResult();
        await WithinPatience(stopping);

        // Then the second worker runs all the new jobs, and the job in progress is still acknowledged
        Assert.True((await WithinPatience(inProgress)).Reply!.IsAccepted);
        Assert.All(await WithinPatience(Task.WhenAll(later)), result => Assert.True(result.Reply!.IsAccepted));
        Assert.Equal(["a", "b", "c", "d"], (await secondRuns.NextAsync(4)).Order());
        Assert.Equal("in-progress", await firstRuns.NextAsync());
        Assert.True(firstRuns.IsEmpty);
    }

    [Fact]
    public async Task Stopping_subscriber_processes_the_events_already_queued()
    {
        // Given a subscriber still busy with the first of five events
        var busy = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var processed = new Inbox<int>();
        var subscriber = await _bus.ConnectAsync();
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.>"), DeliveryMode.EveryMessage, async (price, _, _) =>
        {
            busy.TrySetResult();
            await release.Task;
            processed.Add(price.Value);
        });
        var publisher = await _bus.ConnectAsync();
        for (var value = 1; value <= 5; value++)
        {
            await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(value), CancellationToken.None);
        }

        await busy.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // When it stops
        var stopping = subscriber.DisposeAsync().AsTask();
        release.SetResult();
        await WithinPatience(stopping);

        // Then it processed all five, in order, before stopping
        Assert.Equal([1, 2, 3, 4, 5], await processed.NextAsync(5));
    }

    [Fact]
    public async Task Handler_that_never_finishes_is_cancelled_after_the_drain_delay()
    {
        // Given a subscriber whose handler waits until it is cancelled
        var cancelled = new TaskCompletionSource();
        var busy = new TaskCompletionSource();
        var subscriber = await _bus.ConnectAsync();
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.>"), DeliveryMode.EveryMessage, async (_, _, cancellationToken) =>
        {
            busy.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                cancelled.TrySetResult();
                throw;
            }
        });
        await (await _bus.ConnectAsync()).PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(1), CancellationToken.None);
        await busy.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // When it stops and the drain delay elapses
        var stopping = subscriber.DisposeAsync().AsTask();
        Assert.False(stopping.IsCompleted);
        _bus.Time.Advance(_drainTimeout);
        await stopping.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // Then the handler was cancelled and the process stopped
        await cancelled.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Responder_still_running_when_its_process_stops_sends_its_reply()
    {
        // Given a responder busy with a request
        var answering = new TaskCompletionSource();
        var answer = new TaskCompletionSource<SquareReply>();
        var responding = await _bus.ConnectAsync();
        responding.Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (_, _, _) =>
        {
            answering.TrySetResult();
            return new ValueTask<SquareReply>(answer.Task);
        });
        var pending = (await _bus.ConnectAsync()).RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(3), _timeout, CancellationToken.None);
        await answering.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // When its process stops while the reply is being computed
        var stopping = responding.DisposeAsync().AsTask();
        answer.SetResult(new SquareReply(9));
        await WithinPatience(stopping);

        // Then the reply still reaches the asker, and stopping does not fail
        Assert.Equal(9, (await WithinPatience(pending)).Reply!.Value);
    }

    [Fact]
    public async Task Disposed_subscription_stops_without_losing_its_queued_events()
    {
        // Given a subscription still busy with the first of three events
        var busy = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var processed = new Inbox<int>();
        var subscriber = await _bus.ConnectAsync();
        var subscription = subscriber.Subscribe<PriceChanged>(new TopicPattern("md.>"), DeliveryMode.EveryMessage, async (price, _, _) =>
        {
            busy.TrySetResult();
            await release.Task;
            processed.Add(price.Value);
        });
        var publisher = await _bus.ConnectAsync();
        for (var value = 1; value <= 3; value++)
        {
            await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(value), CancellationToken.None);
        }

        await busy.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // When only that subscription is disposed, then an event published
        var disposing = subscription.DisposeAsync().AsTask();
        await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(4), CancellationToken.None);
        release.SetResult();
        await WithinPatience(disposing);

        // Then the three queued events were processed, and the later one never reached it
        Assert.Equal([1, 2, 3], await processed.NextAsync(3));
        Assert.True(processed.IsEmpty);
    }

    public ValueTask DisposeAsync()
        => _bus.DisposeAsync();

    /// <summary>
    /// Bounds a wait in real time: timeouts run on a manual clock here, so a regression must fail the test, not hang it.
    /// </summary>
    private static Task WithinPatience(Task task)
        => task.WaitAsync(_patience, TestContext.Current.CancellationToken);

    private static Task<T> WithinPatience<T>(Task<T> task)
        => task.WaitAsync(_patience, TestContext.Current.CancellationToken);
}
