using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Njord.Bus;
using Njord.Bus.Protocol;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Contracts.History;
using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Host;

/// <summary>
/// Carries out the <see cref="LoadHistory"/> commands of the bus (docs/04-protocole-bus.md §11): acknowledges each at
/// once, loads in the background, publishes a <see cref="HistoryDayReady"/> for each day as soon as it can be read
/// from the data folder, then a <see cref="HistoryLoadFinished"/>. Loads still running when the Host stops are
/// interrupted, and finished as such.
/// </summary>
internal sealed class HistoryLoadService : IHostedService, IDisposable
{
    private readonly IBusConnector _connector;
    private readonly IClock _clock;
    private readonly TimeProvider _timeProvider;
    private readonly IServiceProvider _services;
    private readonly ILogger<BusClient> _busLogger;
    private readonly ILogger<HistoryLoadService> _logger;
    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentDictionary<Guid, Task> _runningLoads = new();
    private BusClient? _bus;
    private IAsyncDisposable? _handler;

    public HistoryLoadService(
        IBusConnector connector,
        IClock clock,
        TimeProvider timeProvider,
        IServiceProvider services,
        ILogger<BusClient> busLogger,
        ILogger<HistoryLoadService> logger)
    {
        _connector = connector;
        _clock = clock;
        _timeProvider = timeProvider;
        _services = services;
        _busLogger = busLogger;
        _logger = logger;
    }

    #region Lifetime

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _bus = await BusClient.ConnectAsync(_connector, _clock, _timeProvider, _busLogger, cancellationToken).ConfigureAwait(false);
        _handler = _bus.Handle<LoadHistory>(new TopicPattern(HistoryTopics.Load), HandleAsync);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_handler is not null)
        {
            await _handler.DisposeAsync().ConfigureAwait(false);
        }

        await _stopping.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(_runningLoads.Values).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (_bus is not null)
        {
            await _bus.DisposeAsync().ConfigureAwait(false);
        }
    }

    public void Dispose()
        => _stopping.Dispose();

    #endregion

    #region Loading

    private ValueTask<CommandAcknowledgement> HandleAsync(LoadHistory command, MessageContext context, CancellationToken cancellationToken)
    {
        var load = HistoryLoadCommand.TryRead(command, out var rejection);
        if (load is null)
        {
            return Reject(command.LoadId, rejection!);
        }

        if (_stopping.IsCancellationRequested)
        {
            return Reject(command.LoadId, "The Host is stopping.");
        }

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = RunWhenRegisteredAsync(load, start.Task);
        if (!_runningLoads.TryAdd(load.LoadId, run))
        {
            start.SetCanceled(CancellationToken.None);
            return Reject(command.LoadId, $"Load {load.LoadId:N} is already running.");
        }

        HostLog.HistoryLoadStarted(_logger, load.LoadId, load.Series, load.Days.First, load.Days.Last);
        start.SetResult();
        return ValueTask.FromResult(CommandAcknowledgement.Accepted);
    }

    private ValueTask<CommandAcknowledgement> Reject(Guid loadId, string reason)
    {
        HostLog.HistoryLoadRejected(_logger, loadId, reason);
        return ValueTask.FromResult(CommandAcknowledgement.Rejected(reason));
    }

    /// <summary>Runs the load once it is registered as running, so that it is removed only after being added.</summary>
    private async Task RunWhenRegisteredAsync(HistoryLoadCommand load, Task registered)
    {
        try
        {
            await registered.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Another load with the same identifier is running: this one never starts.
            return;
        }

        try
        {
            await RunAsync(load).ConfigureAwait(false);
        }
        finally
        {
            _runningLoads.TryRemove(load.LoadId, out _);
        }
    }

    private async Task RunAsync(HistoryLoadCommand load)
    {
        HistoryLoadFinished finished;
        try
        {
            var failure = await LoadAsync(load).ConfigureAwait(false);
            finished = Finish(load.LoadId, failure);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            finished = new HistoryLoadFinished(load.LoadId, HistoryLoadOutcome.Interrupted, "The Host stopped.", null, null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failure of the store or of a plugin: reported to the sender rather than lost with the task.
            HostLog.HistoryLoadFailed(_logger, load.LoadId, exception);
            finished = new HistoryLoadFinished(load.LoadId, HistoryLoadOutcome.Failed, exception.Message, null, null);
        }

        HostLog.HistoryLoadFinished(_logger, load.LoadId, finished.Outcome, finished.Reason);
        await _bus!.PublishAsync(new BusTopic(HistoryTopics.Finished(load.LoadId)), finished, CancellationToken.None).ConfigureAwait(false);
    }

    private Task<HistoryFailure?> LoadAsync(HistoryLoadCommand load)
    {
        if (load.Series.Type.Kind == MarketDataKind.Trades)
        {
            return LoadAsync<Trade>(load);
        }

        if (load.Series.Type.Kind == MarketDataKind.Quotes)
        {
            return LoadAsync<Quote>(load);
        }

        return LoadAsync<Bar>(load);
    }

    private Task<HistoryFailure?> LoadAsync<TEvent>(HistoryLoadCommand load)
        where TEvent : struct, IMarketDataEvent
    {
        var topic = new BusTopic(HistoryTopics.DayReady(load.LoadId));
        // Resolved on the first load, so the data folder is only created when used.
        var history = _services.GetRequiredService<HistoricalDataService>();
        return history.LoadAsync<TEvent>(
            load.Series,
            load.Days,
            async (day, cancellationToken) =>
            {
                var ready = new HistoryDayReady(load.LoadId, day.Day, day.EventCount, day.IsComplete, day.WasDownloaded);
                await _bus!.PublishAsync(topic, ready, cancellationToken).ConfigureAwait(false);
            },
            _stopping.Token);
    }

    private static HistoryLoadFinished Finish(Guid loadId, HistoryFailure? failure)
    {
        if (failure is null)
        {
            return new HistoryLoadFinished(loadId, HistoryLoadOutcome.Succeeded, null, null, null);
        }

        var outcome = HistoryLoadOutcome.ProviderFailed;
        var reason = failure.ProviderFailure?.Message ?? "The provider failed.";
        if (failure.Reason == HistoryFailureReason.NoProvider)
        {
            outcome = HistoryLoadOutcome.NoProvider;
            reason = "No provider serves this source.";
        }

        return new HistoryLoadFinished(loadId, outcome, reason, failure.Days.First, failure.Days.Last);
    }

    #endregion
}
