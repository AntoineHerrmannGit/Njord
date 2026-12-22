using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Njord.Bus;
using Njord.Bus.Protocol;
using Njord.Bus.Topics;
using Njord.Contracts.History;
using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Reference.CorporateActions;

namespace Njord.Host;

/// <summary>
/// Carries out the <see cref="LoadHistory"/> commands of the bus (docs/04-protocole-bus.md §11): finds the instrument of
/// the symbol, acknowledges, then in the background publishes a <see cref="HistoryLoadStarted"/>, updates the splits and
/// dividends of a share or a fund unless they were in the last day, loads, publishes a
/// <see cref="HistoryDayReady"/> for each day as soon as it can be read from the data folder, then a
/// <see cref="HistoryLoadFinished"/>. Loads still running when the Host stops are interrupted, and finished as such.
/// </summary>
internal sealed class HistoryLoadService : IHostedService, IDisposable
{
    private readonly IBusClientFactory _busClients;
    private readonly HistoryLoadPlanner _planner;
    private readonly CorporateActionUpdate _corporateActions;
    private readonly CorporateActionUpdateRunner _corporateActionRunner;
    private readonly HistoricalDataService _history;
    private readonly ILogger<HistoryLoadService> _logger;
    private readonly BackgroundJobs _loads = new();
    private BusClient? _bus;
    private IAsyncDisposable? _handler;

    public HistoryLoadService(
        IBusClientFactory busClients,
        HistoryLoadPlanner planner,
        CorporateActionUpdate corporateActions,
        CorporateActionUpdateRunner corporateActionRunner,
        HistoricalDataService history,
        ILogger<HistoryLoadService> logger)
    {
        _busClients = busClients;
        _planner = planner;
        _corporateActions = corporateActions;
        _corporateActionRunner = corporateActionRunner;
        _history = history;
        _logger = logger;
    }

    #region Lifetime

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _bus = await _busClients.ConnectAsync(cancellationToken).ConfigureAwait(false);
        _handler = _bus.Handle<LoadHistory>(new TopicPattern(HistoryTopics.Load), HandleAsync);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_handler is not null)
        {
            await _handler.DisposeAsync().ConfigureAwait(false);
        }

        await _loads.StopAsync(cancellationToken).ConfigureAwait(false);
        if (_bus is not null)
        {
            await _bus.DisposeAsync().ConfigureAwait(false);
        }
    }

    public void Dispose()
        => _loads.Dispose();

    #endregion

    #region Loading

    private async ValueTask<CommandAcknowledgement> HandleAsync(LoadHistory message, MessageContext context, CancellationToken cancellationToken)
    {
        var command = HistoryLoadCommand.TryRead(message, out var unreadable);
        if (command is null)
        {
            return Reject(message.LoadId, unreadable!);
        }

        var (load, unplanned) = await _planner.PlanAsync(command, cancellationToken).ConfigureAwait(false);
        if (load is null)
        {
            return Reject(message.LoadId, unplanned!);
        }

        var refusal = _loads.TryStart(load.LoadId, stopping => RunAsync(load, stopping));
        if (refusal is not null)
        {
            return Reject(message.LoadId, refusal);
        }

        return CommandAcknowledgement.Accepted;
    }

    private CommandAcknowledgement Reject(Guid loadId, string reason)
    {
        HostLog.HistoryLoadRejected(_logger, loadId, reason);
        return CommandAcknowledgement.Rejected(reason);
    }

    private async Task RunAsync(HistoryLoad load, CancellationToken stopping)
    {
        HostLog.HistoryLoadStarted(_logger, load.LoadId, load.Series, load.Days.First, load.Days.Last);
        HistoryLoadFinished finished;
        try
        {
            await PublishStartAsync(load, stopping).ConfigureAwait(false);
            await UpdateCorporateActionsAsync(load, stopping).ConfigureAwait(false);
            var failure = await LoadAsync(load, stopping).ConfigureAwait(false);
            finished = Finish(load.LoadId, failure);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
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

    private ValueTask PublishStartAsync(HistoryLoad load, CancellationToken cancellationToken)
    {
        var symbols = load.Symbols
            .Select(period => new HistorySymbolPeriod(period.Symbol.Text, period.Days.First, period.Days.Last))
            .ToList();
        var started = new HistoryLoadStarted(load.LoadId, load.Series.Instrument, load.Days.First, load.Days.Last, symbols);
        return _bus!.PublishAsync(new BusTopic(HistoryTopics.Started(load.LoadId)), started, cancellationToken);
    }

    /// <summary>
    /// Updates the splits and dividends of the instrument as the command of the user does, under the identifier of the
    /// load; does nothing for an instrument that has none, or when the source does not list them.
    /// </summary>
    private Task UpdateCorporateActionsAsync(HistoryLoad load, CancellationToken stopping)
    {
        if (_corporateActions.FindObstacle(load.Instrument, load.Series.Source) is not null)
        {
            return Task.CompletedTask;
        }

        return _corporateActionRunner.RunAsync(_bus!, load.LoadId, load.Instrument, load.Series.Source, onlyIfOutdated: true, stopping);
    }

    private Task<HistoryFailure?> LoadAsync(HistoryLoad load, CancellationToken cancellationToken)
    {
        if (load.Series.Type.Kind == MarketDataKind.Trades)
        {
            return LoadAsync<Trade>(load, cancellationToken);
        }

        if (load.Series.Type.Kind == MarketDataKind.Quotes)
        {
            return LoadAsync<Quote>(load, cancellationToken);
        }

        return LoadAsync<Bar>(load, cancellationToken);
    }

    private Task<HistoryFailure?> LoadAsync<TEvent>(HistoryLoad load, CancellationToken stopping)
        where TEvent : struct, IMarketDataEvent
    {
        var topic = new BusTopic(HistoryTopics.DayReady(load.LoadId));
        return _history.LoadAsync<TEvent>(
            load.Series,
            load.Days,
            async (day, cancellationToken) =>
            {
                var ready = new HistoryDayReady(load.LoadId, day.Day, day.EventCount, day.IsComplete, day.WasDownloaded);
                await _bus!.PublishAsync(topic, ready, cancellationToken).ConfigureAwait(false);
            },
            stopping);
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
