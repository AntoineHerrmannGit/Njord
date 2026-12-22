using Microsoft.Extensions.Logging;
using Njord.Bus;
using Njord.Bus.Topics;
using Njord.Contracts.Reference;
using Njord.Domain.MarketData;
using Njord.Reference;
using Njord.Reference.CorporateActions;

namespace Njord.Host;

/// <summary>
/// Carries out an update of corporate actions and publishes its end, the same way whether a user sent the command
/// <see cref="UpdateCorporateActions"/> or a load of history needs it.
/// </summary>
internal sealed class CorporateActionUpdateRunner
{
    private readonly CorporateActionUpdate _update;
    private readonly ILogger<CorporateActionUpdateRunner> _logger;

    public CorporateActionUpdateRunner(CorporateActionUpdate update, ILogger<CorporateActionUpdateRunner> logger)
    {
        _update = update;
        _logger = logger;
    }

    /// <summary>
    /// Updates the actions of <paramref name="instrument"/> from <paramref name="source"/> and publishes
    /// <see cref="CorporateActionsUpdated"/> for <paramref name="updateId"/> through <paramref name="bus"/>. A failure is
    /// published, not thrown, so that a load of history goes on without the update.
    /// </summary>
    public async Task RunAsync(
        BusClient bus, Guid updateId, InstrumentEntry instrument, DataSource source, bool onlyIfOutdated, CancellationToken stopping)
    {
        CorporateActionsUpdated updated;
        try
        {
            var report = await _update.UpdateAsync(instrument, source, onlyIfOutdated, stopping).ConfigureAwait(false);
            updated = new CorporateActionsUpdated(
                updateId, instrument.Id, instrument.LatestSymbol.Text, OutcomeOf(report), report.Failure,
                report.AddedCount, report.CorrectedCount, report.WithdrawnCount, report.Warnings);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            updated = Stopped(updateId, instrument, CorporateActionUpdateOutcome.Interrupted, "The Host stopped.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failure of the store or of a plugin: reported to the sender rather than lost with the task.
            HostLog.CorporateActionUpdateFailed(_logger, updateId, exception);
            updated = Stopped(updateId, instrument, CorporateActionUpdateOutcome.Failed, exception.Message);
        }

        HostLog.CorporateActionsUpdated(_logger, updateId, updated.Symbol, source, updated.Outcome, updated.AddedCount, updated.Reason);
        var topic = new BusTopic(ReferenceTopics.CorporateActionsUpdated(updateId));
        await bus.PublishAsync(topic, updated, CancellationToken.None).ConfigureAwait(false);
    }

    private static CorporateActionUpdateOutcome OutcomeOf(CorporateActionUpdateReport report)
    {
        if (report.Failure is not null)
        {
            return CorporateActionUpdateOutcome.ProviderFailed;
        }

        return report.WasUpToDate ? CorporateActionUpdateOutcome.UpToDate : CorporateActionUpdateOutcome.Succeeded;
    }

    private static CorporateActionsUpdated Stopped(Guid updateId, InstrumentEntry instrument, CorporateActionUpdateOutcome outcome, string reason)
        => new(updateId, instrument.Id, instrument.LatestSymbol.Text, outcome, reason, 0, 0, 0, []);
}
