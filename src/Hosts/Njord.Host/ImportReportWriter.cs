using Njord.Reference;

namespace Njord.Host;

/// <summary>
/// Writes what an import did for the user: each instrument when there are a few, the counts when a family brought many,
/// and always the instruments refused, with why, and the warnings of the provider.
/// </summary>
internal static class ImportReportWriter
{
    private const int ListedInstruments = 10;

    public static async Task WriteAsync(string request, ImportReport report, TextWriter output)
    {
        if (report.Failure is not null)
        {
            await output.WriteLineAsync($"{request}: not imported. {report.Failure}").ConfigureAwait(false);
            return;
        }

        var instruments = report.Instruments;
        if (instruments.Count <= ListedInstruments)
        {
            foreach (var instrument in instruments)
            {
                await output.WriteLineAsync(Describe(instrument)).ConfigureAwait(false);
            }
        }
        else
        {
            var counts = string.Join(", ", instruments
                .GroupBy(instrument => instrument.Outcome)
                .OrderBy(group => group.Key)
                .Select(group => $"{group.Count()} {Verb(group.Key)}"));
            await output.WriteLineAsync($"{request}: {instruments.Count} instruments, {counts}.").ConfigureAwait(false);
            foreach (var refused in instruments.Where(instrument => instrument.Outcome == ImportOutcome.Refused))
            {
                await output.WriteLineAsync(Describe(refused)).ConfigureAwait(false);
            }
        }

        foreach (var warning in report.Warnings)
        {
            await output.WriteLineAsync($"  warning: {warning}").ConfigureAwait(false);
        }
    }

    private static string Describe(ImportedInstrument instrument)
    {
        if (instrument.Outcome == ImportOutcome.Refused)
        {
            return $"{instrument.Symbol}: refused. {instrument.Reason}";
        }

        return $"{instrument.Symbol}: {Verb(instrument.Outcome)} ({instrument.Instrument}).";
    }

    private static string Verb(ImportOutcome outcome)
    {
        switch (outcome)
        {
            case ImportOutcome.Imported:
                return "imported";
            case ImportOutcome.Completed:
                return "completed";
            case ImportOutcome.AlreadyKnown:
                return "already known";
            case ImportOutcome.Refused:
                return "refused";
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Not an outcome of an import.");
        }
    }
}
