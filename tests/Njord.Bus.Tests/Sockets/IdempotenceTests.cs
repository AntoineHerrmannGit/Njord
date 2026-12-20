using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Protocol;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;

namespace Njord.Bus.Tests.Sockets;

public sealed class IdempotenceTests : IAsyncLifetime
{
    private const int CommandReceivedAgainEvent = 1010;
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly BusTopic _jobs = new("backtest.run");
    private static readonly BusTopic _squares = new("math.square");
    private static readonly SocketBusSettings _fast = new()
    {
        Reconnection = new BusReconnection { InitialDelay = TimeSpan.FromMilliseconds(10), MaximumDelay = TimeSpan.FromMilliseconds(50) },
    };

    private readonly SocketBusFixture _bus = new();
    private readonly List<BusClient> _clients = [];
    private readonly RecordingLogger<BusClient> _workerLog = new();
    private CuttableLink _link = null!;

    public async ValueTask InitializeAsync()
    {
        await _bus.StartAsync();
        _link = new CuttableLink(_bus.SocketPath);
        _link.Start();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        await _link.DisposeAsync();
        await _bus.DisposeAsync();
    }

    #region Commands

    [Fact]
    public async Task Command_whose_acknowledgement_is_lost_is_sent_again_and_executed_once()
    {
        // Given a worker that cuts the link of the sender as soon as it receives a job, so that its acknowledgement is lost
        var worker = await ConnectAsync(_bus.SocketPath, _workerLog);
        var executions = new List<Guid>();
        worker.Handle<RunJob>(new TopicPattern("backtest.run"), (_, context, _) =>
        {
            executions.Add(context.MessageId);
            _link.Cut();
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        });
        await worker.FlushAsync(TestContext.Current.CancellationToken);
        var sender = await ConnectAsync(_link.SocketPath, NullLogger<BusClient>.Instance);
        var lost = StateAsync(sender, BusConnectionState.Reconnecting);

        // When the sender sends a job, and its link comes back once it saw it lost
        var sending = sender.SendAsync(_jobs, new RunJob("momentum-1842"), _patience, TestContext.Current.CancellationToken);
        await lost;
        _link.Restore();
        var result = await sending;

        // Then the job was sent again, executed once, and acknowledged
        Assert.Equal(ReplyStatus.Replied, result.Status);
        Assert.True(result.Reply!.IsAccepted);
        Assert.Single(executions);
        Assert.Single(_workerLog.MessagesOf(CommandReceivedAgainEvent));
    }

    [Fact]
    public async Task Command_sent_while_the_link_is_down_waits_and_is_acknowledged_once_back()
    {
        // Given a worker, and a sender whose link is down
        var worker = await ConnectAsync(_bus.SocketPath, _workerLog);
        var executions = 0;
        worker.Handle<RunJob>(new TopicPattern("backtest.run"), (_, _, _) =>
        {
            Interlocked.Increment(ref executions);
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        });
        await worker.FlushAsync(TestContext.Current.CancellationToken);
        var sender = await ConnectAsync(_link.SocketPath, NullLogger<BusClient>.Instance);
        var lost = StateAsync(sender, BusConnectionState.Reconnecting);
        _link.Cut();
        await lost;

        // When it sends a job, then the link comes back
        var sending = sender.SendAsync(_jobs, new RunJob("momentum-2001"), _patience, TestContext.Current.CancellationToken);
        Assert.False(sending.IsCompleted);
        _link.Restore();
        var result = await sending;

        // Then
        Assert.Equal(ReplyStatus.Replied, result.Status);
        Assert.Equal(1, executions);
        Assert.Empty(_workerLog.MessagesOf(CommandReceivedAgainEvent));
    }

    #endregion

    #region Requests

    [Fact]
    public async Task Request_whose_reply_is_lost_is_asked_again_with_the_same_identifier()
    {
        // Given a responder that cuts the link of the asker on the first request it receives
        var responder = await ConnectAsync(_bus.SocketPath, _workerLog);
        var identifiers = new List<Guid>();
        responder.Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (request, context, _) =>
        {
            identifiers.Add(context.MessageId);
            if (identifiers.Count == 1)
            {
                _link.Cut();
            }

            return ValueTask.FromResult(new SquareReply(request.Value * request.Value));
        });
        await responder.FlushAsync(TestContext.Current.CancellationToken);
        var asker = await ConnectAsync(_link.SocketPath, NullLogger<BusClient>.Instance);
        var lost = StateAsync(asker, BusConnectionState.Reconnecting);

        // When
        var asking = asker.RequestAsync<SquareRequest, SquareReply>(_squares, new SquareRequest(12), _patience, TestContext.Current.CancellationToken);
        await lost;
        _link.Restore();
        var result = await asking;

        // Then it was answered twice, a request having no effect, under the same identifier
        Assert.Equal(144, result.Reply!.Value);
        Assert.Equal(2, identifiers.Count);
        Assert.Equal(identifiers[0], identifiers[1]);
        Assert.Empty(_workerLog.MessagesOf(CommandReceivedAgainEvent));
    }

    #endregion

    private async Task<BusClient> ConnectAsync(string socketPath, Microsoft.Extensions.Logging.ILogger<BusClient> logger)
    {
        var connector = new SocketBusConnector(socketPath, _bus.Catalogs, _fast, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        var client = await BusClient.ConnectAsync(connector, _bus.Clock, TimeProvider.System, logger, TestContext.Current.CancellationToken);
        _clients.Add(client);
        return client;
    }

    private static Task StateAsync(BusClient client, BusConnectionState state)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.ConnectionStateChanged += (_, change) =>
        {
            if (change.State == state)
            {
                reached.TrySetResult();
            }
        };
        return reached.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
    }
}
