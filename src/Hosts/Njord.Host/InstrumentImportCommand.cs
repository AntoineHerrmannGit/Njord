using Njord.Contracts.Reference;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Reference;

namespace Njord.Host;

/// <summary>Reads the <see cref="ImportInstruments"/> commands of the bus, and writes how each import ended.</summary>
internal static class InstrumentImportCommand
{
    /// <summary>Why <paramref name="command"/> cannot be carried out; null, with its <paramref name="source"/>, when it can.</summary>
    public static string? FindRejection(ImportInstruments command, IReadOnlyCollection<DataSource> installed, out DataSource source)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(installed);
        source = default;
        if (command.ImportId == Guid.Empty)
        {
            return "The import has no identifier.";
        }

        if (!NjordSymbol.TryParse(command.Request, out _) && !NjordChain.TryParse(command.Request, out _))
        {
            return $"'{command.Request}' is neither a Njord symbol, such as EQ:AAPL.US, nor a family, such as FUT:ES or OPT:AAPL.US.";
        }

        return SourceChoice.FindRejection(command.Source, installed, "reference data", out source);
    }

    /// <summary>The end of <paramref name="command"/>, as <paramref name="report"/> tells it.</summary>
    public static InstrumentImportFinished Finish(ImportInstruments command, ImportReport report)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(report);
        if (report.Failure is not null)
        {
            return Stopped(command, InstrumentImportOutcome.ProviderFailed, report.Failure);
        }

        var refused = report.Instruments.Where(instrument => instrument.Outcome == ImportOutcome.Refused).ToList();
        var firstRefused = refused
            .Take(InstrumentImportFinished.LargestRefusedCount)
            .Select(instrument => new RefusedInstrument(instrument.Symbol, instrument.Reason ?? "Refused."))
            .ToList();
        return new InstrumentImportFinished(
            command.ImportId,
            command.Request,
            refused.Count == 0 ? InstrumentImportOutcome.Succeeded : InstrumentImportOutcome.SomeRefused,
            null,
            CountOf(report, ImportOutcome.Imported),
            CountOf(report, ImportOutcome.Completed),
            CountOf(report, ImportOutcome.AlreadyKnown),
            refused.Count,
            firstRefused,
            report.Warnings);
    }

    /// <summary>The end of <paramref name="command"/> when nothing was imported, for <paramref name="reason"/>.</summary>
    public static InstrumentImportFinished Stopped(ImportInstruments command, InstrumentImportOutcome outcome, string reason)
    {
        ArgumentNullException.ThrowIfNull(command);
        return new InstrumentImportFinished(command.ImportId, command.Request, outcome, reason, 0, 0, 0, 0, [], []);
    }

    private static int CountOf(ImportReport report, ImportOutcome outcome)
        => report.Instruments.Count(instrument => instrument.Outcome == outcome);
}
