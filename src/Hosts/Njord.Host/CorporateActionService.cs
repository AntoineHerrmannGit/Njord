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
using Njord.Reference.CorporateActions;

namespace Njord.Host;

/// <summary>
/// Carries out the <see cref="UpdateCorporateActions"/> commands of the bus (docs/04-protocole-bus.md §12): acknowledges
/// each at once, then updates in the background.
/// </summary>
internal sealed class CorporateActionService : IHostedService, IDisposable
{
    private readonly IBusClientFactory _busClients;
    private readonly InstrumentReference _reference;
    private readonly CorporateActionUpdate _update;
    private readonly CorporateActionUpdateRunner _runner;
    private readonly IClock _clock;
    private readonly ILogger<CorporateActionService> _logger;
    private readonly BackgroundJobs _updates = new();
    private BusClient? _bus;
    private IAsyncDisposable? _handler;

    public CorporateActionService(
        IBusClientFactory busClients,
        InstrumentReference reference,
        CorporateActionUpdate update,
        CorporateActionUpdateRunner runner,
        IClock clock,
        ILogger<CorporateActionService> logger)
    {
        _busClients = busClients;
        _reference = reference;
        _update = update;
        _runner = runner;
        _clock = clock;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _bus = await _busClients.ConnectAsync(cancellationToken).ConfigureAwait(false);
        _handler = _bus.Handle<UpdateCorporateActions>(new TopicPattern(ReferenceTopics.UpdateCorporateActions), HandleAsync);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_handler is not null)
        {
            await _handler.DisposeAsync().ConfigureAwait(false);
        }

        await _updates.StopAsync(cancellationToken).ConfigureAwait(false);
        if (_bus is not null)
        {
            await _bus.DisposeAsync().ConfigureAwait(false);
        }
    }

    public void Dispose()
        => _updates.Dispose();

    private async ValueTask<CommandAcknowledgement> HandleAsync(UpdateCorporateActions command, MessageContext context, CancellationToken cancellationToken)
    {
        var rejection = await StartUpdateAsync(command, cancellationToken).ConfigureAwait(false);
        if (rejection is not null)
        {
            HostLog.CorporateActionUpdateRejected(_logger, command.UpdateId, rejection);
            return CommandAcknowledgement.Rejected(rejection);
        }

        return CommandAcknowledgement.Accepted;
    }

    /// <summary>Starts the update <paramref name="command"/> asks for; returns why when it cannot be carried out.</summary>
    private async Task<string?> StartUpdateAsync(UpdateCorporateActions command, CancellationToken cancellationToken)
    {
        if (command.UpdateId == Guid.Empty)
        {
            return "The update has no identifier.";
        }

        if (!NjordSymbol.TryParse(command.Symbol, out var symbol))
        {
            return $"'{command.Symbol}' is not a Njord symbol, such as EQ:AAPL.US.";
        }

        var rejection = SourceChoice.FindRejection(command.Source, _update.Sources, "corporate actions", out var source);
        if (rejection is not null)
        {
            return rejection;
        }

        var day = command.SymbolDay ?? DayRange.DayOf(_clock.Now);
        var lookup = await _reference.LookUpAsync(symbol, day, cancellationToken).ConfigureAwait(false);
        if (lookup.Entry is null)
        {
            return lookup.Rejection;
        }

        var instrument = lookup.Entry;
        var obstacle = _update.FindObstacle(instrument, source);
        if (obstacle is not null)
        {
            return obstacle;
        }

        return _updates.TryStart(
            command.UpdateId,
            stopping => _runner.RunAsync(_bus!, command.UpdateId, instrument, source, command.OnlyIfOutdated, stopping));
    }
}
