using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;

namespace Njord.Bus.Tests.Sockets;

public sealed class SocketBusTests : IAsyncLifetime
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly BusTopic _square = new("math.square");
    private static readonly BusTopic _jobs = new("worker.run");

    private readonly SocketBusFixture _bus = new();

    public async ValueTask InitializeAsync()
        => await _bus.StartAsync();

    public ValueTask DisposeAsync()
        => _bus.DisposeAsync();

    #region Events between processes

    [Fact]
    public async Task Event_published_by_one_process_reaches_the_subscriber_of_another()
    {
        // Given a subscriber whose subscription the router has processed
        var subscriber = await _bus.ConnectAsync();
        var received = Collect(subscriber, "md.quote.*");
        await subscriber.FlushAsync(TestContext.Current.CancellationToken);
        var publisher = await _bus.ConnectAsync();

        // When
        await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(5_000), TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(5_000, (await received.NextAsync()).Value);
    }

    [Fact]
    public async Task Burst_of_events_arrives_complete_and_in_order()
    {
        // Given
        var subscriber = await _bus.ConnectAsync();
        var received = Collect(subscriber, "md.>");
        await subscriber.FlushAsync(TestContext.Current.CancellationToken);
        var publisher = await _bus.ConnectAsync();

        // When ten thousand events are published at once
        for (var value = 1; value <= 10_000; value++)
        {
            await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(value), TestContext.Current.CancellationToken);
        }

        // Then they all arrive, in publication order
        var values = (await received.NextAsync(10_000)).Select(price => price.Value);
        Assert.Equal(Enumerable.Range(1, 10_000), values);
    }

    [Fact]
    public async Task Large_message_crosses_the_socket_intact()
    {
        // Given a worker
        var worker = await _bus.ConnectAsync();
        var names = new Inbox<string>();
        worker.Handle<RunJob>(new TopicPattern("worker.run"), (job, _, _) =>
        {
            names.Add(job.Name);
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        });
        await worker.FlushAsync(TestContext.Current.CancellationToken);
        var sender = await _bus.ConnectAsync();

        // When a command of two megabytes is sent
        var name = new string('x', 2 * 1024 * 1024);
        var result = await sender.SendAsync(_jobs, new RunJob(name), _timeout, TestContext.Current.CancellationToken);

        // Then it arrives whole and is acknowledged
        Assert.True(result.Reply!.IsAccepted);
        Assert.Equal(name, await names.NextAsync());
    }

    #endregion

    #region Requests and commands between processes

    [Fact]
    public async Task Request_is_answered_by_a_responder_in_another_process()
    {
        // Given
        var responder = await _bus.ConnectAsync();
        responder.Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (request, _, _) =>
            ValueTask.FromResult(new SquareReply(request.Value * request.Value)));
        await responder.FlushAsync(TestContext.Current.CancellationToken);
        var asker = await _bus.ConnectAsync();

        // When
        var result = await asker.RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(12), _timeout, TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(144, result.Reply!.Value);
    }

    [Fact]
    public async Task Request_nobody_answers_fails_at_once()
    {
        // Given
        var asker = await _bus.ConnectAsync();

        // When
        var result = await asker.RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(12), _timeout, TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(ReplyStatus.NoResponder, result.Status);
    }

    [Fact]
    public async Task Commands_are_shared_in_turn_between_worker_processes()
    {
        // Given two worker processes
        var first = new Inbox<string>();
        var second = new Inbox<string>();
        await StartWorkerAsync(first);
        await StartWorkerAsync(second);
        var sender = await _bus.ConnectAsync();

        // When four jobs are sent
        foreach (var name in new[] { "a", "b", "c", "d" })
        {
            await sender.SendAsync(_jobs, new RunJob(name), _timeout, TestContext.Current.CancellationToken);
        }

        // Then each worker runs two of them
        var jobs = (await first.NextAsync(2)).Concat(await second.NextAsync(2)).Order();
        Assert.Equal(["a", "b", "c", "d"], jobs);
    }

    #endregion

    #region Connection lifetime

    [Fact]
    public async Task Router_forgets_the_subscriptions_of_a_process_that_leaves()
    {
        // Given a responder process that then leaves
        var responder = await _bus.ConnectAsync();
        responder.Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (request, _, _) =>
            ValueTask.FromResult(new SquareReply(request.Value)));
        await responder.FlushAsync(TestContext.Current.CancellationToken);
        await responder.DisposeAsync();
        var asker = await _bus.ConnectAsync();

        // When a request is sent once the router noticed the departure
        RequestResult<SquareReply> result;
        do
        {
            result = await asker.RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(1), _timeout, TestContext.Current.CancellationToken);
        }
        while (result.IsReplied);

        // Then nobody answers any more
        Assert.Equal(ReplyStatus.NoResponder, result.Status);
    }

    [Fact]
    public async Task Process_learns_that_the_router_stopped()
    {
        // Given a connected process
        var client = await _bus.ConnectAsync();

        // When the router stops
        await _bus.Router.DisposeAsync();

        // Then talking to the router fails explicitly
        await Assert.ThrowsAsync<BusDisconnectedException>(() => client.FlushAsync(TestContext.Current.CancellationToken).AsTask());
    }

    [Fact]
    public async Task Responder_whose_router_stopped_drops_its_reply_and_stops_cleanly()
    {
        // Given a responder busy with a request
        var answering = new TaskCompletionSource();
        var answer = new TaskCompletionSource<SquareReply>();
        var responder = await _bus.ConnectAsync();
        responder.Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (_, _, _) =>
        {
            answering.TrySetResult();
            return new ValueTask<SquareReply>(answer.Task);
        });
        await responder.FlushAsync(TestContext.Current.CancellationToken);
        var asker = await _bus.ConnectAsync();
        _ = asker.RequestAsync<SquareRequest, SquareReply>(_square, new SquareRequest(3), _timeout, TestContext.Current.CancellationToken);
        await answering.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);

        // When the router stops before the reply is ready
        await _bus.Router.DisposeAsync();
        await Assert.ThrowsAsync<BusDisconnectedException>(() => responder.FlushAsync(TestContext.Current.CancellationToken).AsTask());
        answer.SetResult(new SquareReply(9));

        // Then the responder process still stops without failure
        await responder.DisposeAsync();
    }

    [Fact]
    public async Task Connecting_without_a_router_waits_until_the_caller_gives_up()
    {
        // Given no router on the path
        var connector = new SocketBusConnector(SocketBusFixture.NewSocketPath(), _bus.Catalogs, BusLiveness.Default, BusReconnection.Default, _bus.Time, NullLogger<SocketBusConnector>.Instance);
        using var giveUp = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        // When the caller waits, then gives up
        var connecting = BusClient.ConnectAsync(connector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, giveUp.Token);
        _bus.Time.Advance(TimeSpan.FromSeconds(30));
        var stillWaiting = !connecting.IsCompleted;
        await giveUp.CancelAsync();

        // Then
        Assert.True(stillWaiting);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => connecting);
    }

    #endregion

    #region Socket file

    [Fact]
    public async Task Second_router_on_the_same_path_is_refused()
    {
        // Given the running router of the fixture
        await using var second = new SocketBusRouter(_bus.SocketPath, _bus.Catalogs, BusLiveness.Default, _bus.Clock, _bus.Time, NullLogger<SocketBusRouter>.Instance);

        // When / Then
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Router_replaces_the_socket_file_left_by_a_crashed_router()
    {
        // Given a file left on the socket path, nobody listening behind it, as a crashed router leaves it
        var path = SocketBusFixture.NewSocketPath();
        await File.WriteAllBytesAsync(path, [], TestContext.Current.CancellationToken);
        await using var router = new SocketBusRouter(path, _bus.Catalogs, BusLiveness.Default, _bus.Clock, _bus.Time, NullLogger<SocketBusRouter>.Instance);

        // When
        await router.StartAsync(TestContext.Current.CancellationToken);

        // Then clients connect to the new router
        var connector = new SocketBusConnector(path, _bus.Catalogs, BusLiveness.Default, BusReconnection.Default, _bus.Time, NullLogger<SocketBusConnector>.Instance);
        await using var client = await BusClient.ConnectAsync(connector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Stopped_router_removes_its_socket_file()
    {
        // Given
        Assert.True(File.Exists(_bus.SocketPath));

        // When
        await _bus.Router.DisposeAsync();

        // Then
        Assert.False(File.Exists(_bus.SocketPath));
    }

    #endregion

    private static Inbox<PriceChanged> Collect(BusClient client, string pattern)
    {
        var inbox = new Inbox<PriceChanged>();
        client.Subscribe<PriceChanged>(new TopicPattern(pattern), DeliveryMode.EveryMessage, (price, _, _) =>
        {
            inbox.Add(price);
            return ValueTask.CompletedTask;
        });
        return inbox;
    }

    private async Task StartWorkerAsync(Inbox<string> runs)
    {
        var worker = await _bus.ConnectAsync();
        worker.Handle<RunJob>(new TopicPattern("worker.run"), (job, _, _) =>
        {
            runs.Add(job.Name);
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        });
        await worker.FlushAsync(TestContext.Current.CancellationToken);
    }
}
