using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Njord.Bus;
using Njord.Bus.Protocol;
using Njord.Bus.Topics;
using Njord.Contracts.Reference;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;

namespace Njord.Host;

/// <summary>
/// Serves the instrument reference to the other processes over the bus (docs/04-protocole-bus.md §12): resolves a symbol,
/// searches instruments, and imports them in the background. The Host is the only writer of the reference.
/// </summary>
internal sealed class InstrumentReferenceService : IHostedService, IDisposable
{
    private readonly IBusClientFactory _busClients;
    private readonly InstrumentReference _reference;
    private readonly InstrumentImport _import;
    private readonly IClock _clock;
    private readonly ILogger<InstrumentReferenceService> _logger;
    private readonly BackgroundJobs _imports = new();
    private readonly List<IAsyncDisposable> _handlers = [];
    private BusClient? _bus;

    public InstrumentReferenceService(
        IBusClientFactory busClients,
        InstrumentReference reference,
        InstrumentImport import,
        IClock clock,
        ILogger<InstrumentReferenceService> logger)
    {
        _busClients = busClients;
        _reference = reference;
        _import = import;
        _clock = clock;
        _logger = logger;
    }

    private DateOnly Today
        => DayRange.DayOf(_clock.Now);

    #region Lifetime

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _bus = await _busClients.ConnectAsync(cancellationToken).ConfigureAwait(false);
        _handlers.Add(_bus.Respond<ResolveInstrument, ResolvedInstrument>(new TopicPattern(ReferenceTopics.Resolve), ResolveAsync));
        _handlers.Add(_bus.Respond<SearchInstruments, InstrumentSearchResult>(new TopicPattern(ReferenceTopics.Search), SearchAsync));
        _handlers.Add(_bus.Handle<ImportInstruments>(new TopicPattern(ReferenceTopics.Import), HandleImportAsync));
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var handler in _handlers)
        {
            await handler.DisposeAsync().ConfigureAwait(false);
        }

        await _imports.StopAsync(cancellationToken).ConfigureAwait(false);
        if (_bus is not null)
        {
            await _bus.DisposeAsync().ConfigureAwait(false);
        }
    }

    public void Dispose()
        => _imports.Dispose();

    #endregion

    #region Finding instruments

    private async ValueTask<ResolvedInstrument> ResolveAsync(ResolveInstrument request, MessageContext context, CancellationToken cancellationToken)
    {
        if (!NjordSymbol.TryParse(request.Symbol, out var symbol))
        {
            return new ResolvedInstrument(null, $"'{request.Symbol}' is not a Njord symbol, such as EQ:AAPL.US.");
        }

        var lookup = await _reference.LookUpAsync(symbol, request.Day ?? Today, cancellationToken).ConfigureAwait(false);
        if (lookup.Entry is null)
        {
            return new ResolvedInstrument(null, lookup.Rejection);
        }

        return new ResolvedInstrument(new InstrumentSummary(lookup.Entry.Id, lookup.Entry.LatestSymbol.Text, lookup.Entry.Name), null);
    }

    private async ValueTask<InstrumentSearchResult> SearchAsync(SearchInstruments request, MessageContext context, CancellationToken cancellationToken)
    {
        var found = await _reference.SearchAsync(request.Text, request.Day ?? Today, cancellationToken).ConfigureAwait(false);
        var count = Math.Clamp(request.MaximumCount, 0, SearchInstruments.LargestCount);
        var instruments = found
            .Take(count)
            .Select(instrument => new InstrumentSummary(instrument.Id, instrument.Symbol.Text, instrument.Name))
            .ToList();
        return new InstrumentSearchResult(instruments, found.Count);
    }

    #endregion

    #region Importing instruments

    private ValueTask<CommandAcknowledgement> HandleImportAsync(ImportInstruments command, MessageContext context, CancellationToken cancellationToken)
    {
        var rejection = InstrumentImportCommand.FindRejection(command, _import.Sources, out var source);
        rejection ??= _imports.TryStart(command.ImportId, stopping => ImportAsync(command, source, stopping));
        if (rejection is not null)
        {
            HostLog.InstrumentImportRejected(_logger, command.ImportId, rejection);
            return ValueTask.FromResult(CommandAcknowledgement.Rejected(rejection));
        }

        return ValueTask.FromResult(CommandAcknowledgement.Accepted);
    }

    private async Task ImportAsync(ImportInstruments command, DataSource source, CancellationToken stopping)
    {
        HostLog.InstrumentImportStarted(_logger, command.ImportId, command.Request, source);
        InstrumentImportFinished finished;
        try
        {
            var report = await _import.ImportAsync(command.Request, source, Today, stopping).ConfigureAwait(false);
            finished = InstrumentImportCommand.Finish(command, report);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            finished = InstrumentImportCommand.Stopped(command, InstrumentImportOutcome.Interrupted, "The Host stopped.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failure of the store or of a plugin: reported to the sender rather than lost with the task.
            HostLog.InstrumentImportFailed(_logger, command.ImportId, exception);
            finished = InstrumentImportCommand.Stopped(command, InstrumentImportOutcome.Failed, exception.Message);
        }

        HostLog.InstrumentImportFinished(_logger, command.ImportId, finished.Outcome, finished.ImportedCount, finished.RefusedCount, finished.Reason);
        var topic = new BusTopic(ReferenceTopics.ImportFinished(command.ImportId));
        await _bus!.PublishAsync(topic, finished, CancellationToken.None).ConfigureAwait(false);
    }

    #endregion
}
