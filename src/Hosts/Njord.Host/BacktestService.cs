using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Njord.Backtest.Requests;
using Njord.Bus;
using Njord.Bus.Protocol;
using Njord.Bus.Topics;
using Njord.Contracts.Backtests;

namespace Njord.Host;

/// <summary>
/// Carries out the <see cref="RunBacktest"/> and <see cref="StopBacktest"/> commands of the bus
/// (docs/04-protocole-bus.md §13): acknowledges each at once, then runs the backtests in Workers, a limited number at a
/// time, and publishes what they tell. Those still running when the Host stops are stopped, and finished as such.
/// </summary>
internal sealed class BacktestService : IHostedService, IDisposable
{
    private readonly IBusClientFactory _busClients;
    private readonly BacktestWorkerLauncher _launcher;
    private readonly ILogger<BacktestService> _logger;
    private readonly BackgroundJobs _backtests = new();
    private readonly SemaphoreSlim _freeWorkers;
    private BusClient? _bus;
    private IAsyncDisposable? _runHandler;
    private IAsyncDisposable? _stopHandler;

    public BacktestService(
        IBusClientFactory busClients, BacktestWorkerLauncher launcher, IOptions<BacktestWorkerOptions> options, ILogger<BacktestService> logger)
    {
        _busClients = busClients;
        _launcher = launcher;
        _logger = logger;
        _freeWorkers = new SemaphoreSlim(options.Value.MaximumWorkersOrDefault());
    }

    #region Lifetime

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _bus = await _busClients.ConnectAsync(cancellationToken).ConfigureAwait(false);
        _runHandler = _bus.Handle<RunBacktest>(new TopicPattern(BacktestTopics.Run), HandleRunAsync);
        _stopHandler = _bus.Handle<StopBacktest>(new TopicPattern(BacktestTopics.Stop), HandleStopAsync);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_runHandler is not null)
        {
            await _runHandler.DisposeAsync().ConfigureAwait(false);
        }

        if (_stopHandler is not null)
        {
            await _stopHandler.DisposeAsync().ConfigureAwait(false);
        }

        await _backtests.StopAsync(cancellationToken).ConfigureAwait(false);
        if (_bus is not null)
        {
            await _bus.DisposeAsync().ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        _backtests.Dispose();
        _freeWorkers.Dispose();
    }

    #endregion

    #region Commands

    private ValueTask<CommandAcknowledgement> HandleRunAsync(RunBacktest command, MessageContext context, CancellationToken cancellationToken)
    {
        var rejection = Start(command);
        if (rejection is null)
        {
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        }

        HostLog.BacktestRejected(_logger, command.BacktestId, rejection);
        return ValueTask.FromResult(CommandAcknowledgement.Rejected(rejection));
    }

    /// <summary>Starts the backtest; returns why when it cannot be. What it asks is checked in detail by its Worker.</summary>
    private string? Start(RunBacktest command)
    {
        if (command.BacktestId == Guid.Empty)
        {
            return "The backtest has no identifier.";
        }

        if (BacktestRequestReader.TryRead(command.Request, out var problem) is null)
        {
            return problem;
        }

        return _backtests.TryStart(command.BacktestId, stopping => RunAsync(command, stopping));
    }

    private ValueTask<CommandAcknowledgement> HandleStopAsync(StopBacktest command, MessageContext context, CancellationToken cancellationToken)
    {
        if (_backtests.TryCancel(command.BacktestId))
        {
            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        }

        return ValueTask.FromResult(CommandAcknowledgement.Rejected($"No backtest {command.BacktestId:N} is running."));
    }

    #endregion

    #region Backtests

    private async Task RunAsync(RunBacktest command, CancellationToken stopping)
    {
        BacktestFinished finished;
        try
        {
            finished = await RunInWorkerAsync(command, stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            finished = new BacktestFinished(command.BacktestId, BacktestOutcome.Stopped, ["The backtest was stopped before it started."], [], null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Unexpected: told to the sender rather than lost with the task.
            HostLog.BacktestFailed(_logger, command.BacktestId, exception);
            finished = new BacktestFinished(command.BacktestId, BacktestOutcome.Failed, [exception.Message], [], null);
        }

        HostLog.BacktestFinished(_logger, command.BacktestId, finished.Outcome, finished.Problems);
        await _bus!.PublishAsync(new BusTopic(BacktestTopics.Finished(command.BacktestId)), finished, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<BacktestFinished> RunInWorkerAsync(RunBacktest command, CancellationToken stopping)
    {
        await _freeWorkers.WaitAsync(stopping).ConfigureAwait(false);
        try
        {
            HostLog.BacktestStarted(_logger, command.BacktestId);
            var started = new BacktestStarted(command.BacktestId);
            await _bus!.PublishAsync(new BusTopic(BacktestTopics.Started(command.BacktestId)), started, stopping).ConfigureAwait(false);
            var progressTopic = new BusTopic(BacktestTopics.Progress(command.BacktestId));
            return await _launcher.RunAsync(
                command.BacktestId,
                command.Request,
                progressed => _bus!.PublishAsync(progressTopic, progressed, CancellationToken.None).AsTask(),
                stopping).ConfigureAwait(false);
        }
        finally
        {
            _freeWorkers.Release();
        }
    }

    #endregion
}
