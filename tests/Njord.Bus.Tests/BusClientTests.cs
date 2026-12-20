using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;

namespace Njord.Bus.Tests;

public sealed class BusClientTests : IAsyncLifetime
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private static readonly BusTopic _quote1842 = new("md.quote.1842");
    private static readonly BusTopic _quote7 = new("md.quote.7");
    private static readonly BusTopic _square = new("math.square");
    private static readonly BusTopic _jobs = new("worker.run");

    private readonly BusFixture _bus = new();

    public ValueTask InitializeAsync()
        => ValueTask.CompletedTask;

    public ValueTask DisposeAsync()
        => _bus.DisposeAsync();

    #region Event delivery

    [Fact]
    public async Task Event_reaches_every_subscription_whose_pattern_matches()
    {
        // Given
        var publisher = await _bus.ConnectAsync();
        var byInstrument = Collect<PriceChanged>((await _bus.ConnectAsync()), "md.quote.1842");
        var allQuotes = Collect<PriceChanged>((await _bus.ConnectAsync()), "md.quote.*");
        var otherInstrument = Collect<PriceChanged>((await _bus.ConnectAsync()), "md.quote.7");

        // When
        await publisher.PublishAsync(_quote1842, new PriceChanged(1), CancellationToken.None);
        await publisher.PublishAsync(_quote7, new PriceChanged(2), CancellationToken.None);

        // Then
        Assert.Equal(1, (await byInstrument.NextAsync()).Value);
        Assert.Equal([1, 2], (await allQuotes.NextAsync(2)).Select(price => price.Value));
        Assert.Equal(2, (await otherInstrument.NextAsync()).Value);
        Assert.True(byInstrument.IsEmpty);
    }

    [Fact]
    public async Task Subscription_receives_only_its_message_type()
    {
        // Given
        var publisher = await _bus.ConnectAsync();
        var prices = Collect<PriceChanged>((await _bus.ConnectAsync()), "md.>");

        // When
        await publisher.PublishAsync(_quote1842, new VolumeChanged(10), CancellationToken.None);
        await publisher.PublishAsync(_quote1842, new PriceChanged(11), CancellationToken.None);

        // Then
        Assert.Equal(11, (await prices.NextAsync()).Value);
        Assert.True(prices.IsEmpty);
    }

    [Fact]
    public async Task Events_of_a_producer_arrive_in_order_numbered_by_topic()
    {
        // Given
        var publisher = await _bus.ConnectAsync();
        var received = new Inbox<(int Value, long Sequence)>();
        (await _bus.ConnectAsync()).Subscribe<PriceChanged>(new TopicPattern("md.quote.*"), DeliveryMode.EveryMessage, (price, context, _) =>
        {
            received.Add((price.Value, context.Sequence));
            return ValueTask.CompletedTask;
        });

        // When
        await publisher.PublishAsync(_quote1842, new PriceChanged(1), CancellationToken.None);
        await publisher.PublishAsync(_quote7, new PriceChanged(2), CancellationToken.None);
        await publisher.PublishAsync(_quote1842, new PriceChanged(3), CancellationToken.None);

        // Then
        Assert.Equal([(1, 1L), (2, 1L), (3, 2L)], await received.NextAsync(3));
    }

    [Fact]
    public async Task Failing_handler_does_not_stop_its_subscription()
    {
        // Given
        var publisher = await _bus.ConnectAsync();
        var received = new Inbox<int>();
        (await _bus.ConnectAsync()).Subscribe<PriceChanged>(new TopicPattern("md.>"), DeliveryMode.EveryMessage, (price, _, _) =>
        {
            if (price.Value == 1)
            {
                throw new InvalidOperationException("Handler bug");
            }

            received.Add(price.Value);
            return ValueTask.CompletedTask;
        });

        // When
        await publisher.PublishAsync(_quote1842, new PriceChanged(1), CancellationToken.None);
        await publisher.PublishAsync(_quote1842, new PriceChanged(2), CancellationToken.None);

        // Then
        Assert.Equal(2, await received.NextAsync());
    }

    #endregion

    #region Slow subscribers

    [Fact]
    public async Task Slow_display_receives_only_the_latest_value_of_each_topic()
    {
        // Given a display busy with the first quote
        var received = await PublishWhileHandlerIsBusyAsync(DeliveryMode.LatestPerTopic);

        // Then it skips the intermediate quotes of instrument 1842, but keeps the quote of instrument 7
        Assert.Equal([1, 5, 7], received);
    }

    [Fact]
    public async Task Slow_business_subscriber_receives_every_message()
    {
        // Given a subscriber busy with the first event
        var received = await PublishWhileHandlerIsBusyAsync(DeliveryMode.EveryMessage);

        // Then it receives every event, in order
        Assert.Equal([1, 2, 3, 4, 7, 5], received);
    }

    #endregion

    #region Requests

    [Fact]
    public async Task Request_is_answered_by_its_responder()
    {
        // Given
        (await _bus.ConnectAsync()).Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (request, _, _) =>
            ValueTask.FromResult(new SquareReply(request.Value * request.Value)));

        // When
        var result = await (await _bus.ConnectAsync()).RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(12), _timeout, CancellationToken.None);

        // Then
        Assert.Equal(ReplyStatus.Replied, result.Status);
        Assert.Equal(144, result.Reply!.Value);
    }

    [Fact]
    public async Task Request_without_responder_fails_at_once()
    {
        // When
        var result = await (await _bus.ConnectAsync()).RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(12), _timeout, CancellationToken.None);

        // Then
        Assert.Equal(ReplyStatus.NoResponder, result.Status);
        Assert.Null(result.Reply);
        Assert.Contains("math.square", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_without_reply_times_out()
    {
        // Given a responder that never answers
        var neverAnswered = new TaskCompletionSource<SquareReply>();
        (await _bus.ConnectAsync()).Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (_, _, _) => new ValueTask<SquareReply>(neverAnswered.Task));

        // When the timeout elapses
        var pending = (await _bus.ConnectAsync()).RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(12), _timeout, CancellationToken.None);
        _bus.Time.Advance(_timeout);
        var result = await pending;

        // Then
        Assert.Equal(ReplyStatus.TimedOut, result.Status);
        neverAnswered.SetResult(new SquareReply(0));
    }

    [Fact]
    public async Task Failing_responder_is_reported_to_the_sender()
    {
        // Given
        (await _bus.ConnectAsync()).Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (_, _, _) =>
            throw new InvalidOperationException("Overflow"));

        // When
        var result = await (await _bus.ConnectAsync()).RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(12), _timeout, CancellationToken.None);

        // Then
        Assert.Equal(ReplyStatus.Failed, result.Status);
        Assert.Equal("Overflow", result.Error);
    }

    #endregion

    #region Commands

    [Fact]
    public async Task Command_is_acknowledged_by_its_handler()
    {
        // Given a handler that rejects unnamed jobs
        (await _bus.ConnectAsync()).Handle<RunJob>(new TopicPattern("worker.run"), (job, _, _) =>
            ValueTask.FromResult(job.Name.Length == 0 ? CommandAcknowledgement.Rejected("A job needs a name.") : CommandAcknowledgement.Accepted));
        var sender = await _bus.ConnectAsync();

        // When
        var accepted = await sender.SendAsync(_jobs, new RunJob("backtest"), _timeout, CancellationToken.None);
        var rejected = await sender.SendAsync(_jobs, new RunJob(string.Empty), _timeout, CancellationToken.None);

        // Then
        Assert.True(accepted.Reply!.IsAccepted);
        Assert.False(rejected.Reply!.IsAccepted);
        Assert.Equal("A job needs a name.", rejected.Reply.Reason);
    }

    [Fact]
    public async Task Commands_are_shared_in_turn_between_handlers()
    {
        // Given two workers handling the same commands
        var first = new Inbox<string>();
        var second = new Inbox<string>();
        (await _bus.ConnectAsync()).Handle<RunJob>(new TopicPattern("worker.run"), Worker(first));
        (await _bus.ConnectAsync()).Handle<RunJob>(new TopicPattern("worker.run"), Worker(second));
        var sender = await _bus.ConnectAsync();

        // When four jobs are sent
        foreach (var name in new[] { "a", "b", "c", "d" })
        {
            await sender.SendAsync(_jobs, new RunJob(name), _timeout, CancellationToken.None);
        }

        // Then each worker runs two of them, and no job runs twice
        var jobs = (await first.NextAsync(2)).Concat(await second.NextAsync(2)).Order();
        Assert.Equal(["a", "b", "c", "d"], jobs);
    }

    #endregion

    #region Lifetime

    [Fact]
    public async Task Disposed_responder_no_longer_answers()
    {
        // Given
        var responder = (await _bus.ConnectAsync()).Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (request, _, _) =>
            ValueTask.FromResult(new SquareReply(request.Value)));

        // When
        await responder.DisposeAsync();
        var result = await (await _bus.ConnectAsync()).RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(1), _timeout, CancellationToken.None);

        // Then
        Assert.Equal(ReplyStatus.NoResponder, result.Status);
    }

    [Fact]
    public async Task Disconnected_client_leaves_no_subscription_behind()
    {
        // Given
        var responding = await _bus.ConnectAsync();
        responding.Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (request, _, _) =>
            ValueTask.FromResult(new SquareReply(request.Value)));

        // When
        await responding.DisposeAsync();
        var result = await (await _bus.ConnectAsync()).RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(1), _timeout, CancellationToken.None);

        // Then
        Assert.Equal(ReplyStatus.NoResponder, result.Status);
    }

    #endregion

    private static Inbox<T> Collect<T>(BusClient client, string pattern)
        where T : Serialization.IBusMessage<T>
    {
        var inbox = new Inbox<T>();
        client.Subscribe<T>(new TopicPattern(pattern), DeliveryMode.EveryMessage, (message, _, _) =>
        {
            inbox.Add(message);
            return ValueTask.CompletedTask;
        });
        return inbox;
    }

    private static BusResponder<RunJob, CommandAcknowledgement> Worker(Inbox<string> runs)
        => (job, _, _) =>
        {
            runs.Add(job.Name);
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        };

    /// <summary>
    /// Publishes 1 on instrument 1842, waits until the handler is busy with it, publishes 2, 3, 4 on 1842, 7 on
    /// instrument 7 and 5 on 1842, then frees the handler; returns what the handler received.
    /// </summary>
    private async Task<List<int>> PublishWhileHandlerIsBusyAsync(DeliveryMode mode)
    {
        var publisher = await _bus.ConnectAsync();
        var busy = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var received = new Inbox<int>();
        (await _bus.ConnectAsync()).Subscribe<PriceChanged>(new TopicPattern("md.quote.*"), mode, async (price, _, _) =>
        {
            received.Add(price.Value);
            if (price.Value == 1)
            {
                busy.SetResult();
                await release.Task;
            }
        });

        await publisher.PublishAsync(_quote1842, new PriceChanged(1), CancellationToken.None);
        await busy.Task.WaitAsync(TimeSpan.FromSeconds(10));
        foreach (var value in new[] { 2, 3, 4 })
        {
            await publisher.PublishAsync(_quote1842, new PriceChanged(value), CancellationToken.None);
        }

        await publisher.PublishAsync(_quote7, new PriceChanged(7), CancellationToken.None);
        await publisher.PublishAsync(_quote1842, new PriceChanged(5), CancellationToken.None);
        release.SetResult();

        var expectedCount = mode == DeliveryMode.LatestPerTopic ? 3 : 6;
        return await received.NextAsync(expectedCount);
    }
}
