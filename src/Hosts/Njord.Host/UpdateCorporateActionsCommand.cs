using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Reference;
using Njord.Reference.CorporateActions;

namespace Njord.Host;

/// <summary>
/// <c>Njord.Host update-corporate-actions [--source &lt;source&gt;] &lt;symbol&gt;…</c>: asks a provider for the splits and
/// dividends of shares and funds of the reference, adds those missing to the data folder, then stops; the Host itself
/// does not start. The provider is always asked, even if a load of history just did.
/// </summary>
internal static class UpdateCorporateActionsCommand
{
    public const string Name = "update-corporate-actions";

    public const int Succeeded = 0;
    public const int Incomplete = 1;
    public const int Misused = 2;

    /// <summary>True when <paramref name="args"/> ask for this command rather than for the Host.</summary>
    public static bool IsAsked(string[] args)
        => args.Length > 0 && args[0] == Name;

    /// <summary>Runs the command.</summary>
    /// <returns><see cref="Succeeded"/>, <see cref="Incomplete"/> when an instrument could not be updated, or <see cref="Misused"/>.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        var arguments = ReferenceCommandArguments.TryRead(args, "<symbol>... (EQ:AAPL.US, ETF:SPY.US)", out var misuse);
        if (arguments is null)
        {
            await output.WriteLineAsync(misuse).ConfigureAwait(false);
            return Misused;
        }

        using var host = HostComposition.CreateBuilder(arguments.HostArguments).Build();
        var (update, reference, day) = HostComposition.CorporateActionsOf(host);
        var rejection = SourceChoice.FindRejection(arguments.Source, update.Sources, "corporate actions", out var source);
        if (rejection is not null)
        {
            await LeftOutPluginWriter.WriteAsync(rejection, host, output).ConfigureAwait(false);
            return Misused;
        }

        var complete = true;
        foreach (var request in arguments.Requests)
        {
            var report = await UpdateAsync(request, update, reference, source, day, cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync($"{request}: {Describe(report)}").ConfigureAwait(false);
            foreach (var warning in report.Warnings)
            {
                await output.WriteLineAsync($"  warning: {warning}").ConfigureAwait(false);
            }

            complete = complete && report.Failure is null;
        }

        return complete ? Succeeded : Incomplete;
    }

    private static async Task<CorporateActionUpdateReport> UpdateAsync(
        string request, CorporateActionUpdate update, InstrumentReference reference, DataSource source, DateOnly day, CancellationToken cancellationToken)
    {
        if (!NjordSymbol.TryParse(request, out var symbol))
        {
            return CorporateActionUpdateReport.Failed($"'{request}' is not a Njord symbol, such as EQ:AAPL.US.");
        }

        var lookup = await reference.LookUpAsync(symbol, day, cancellationToken).ConfigureAwait(false);
        if (lookup.Entry is null)
        {
            return CorporateActionUpdateReport.Failed(lookup.Rejection!);
        }

        return await update.UpdateAsync(lookup.Entry, source, onlyIfOutdated: false, cancellationToken).ConfigureAwait(false);
    }

    private static string Describe(CorporateActionUpdateReport report)
    {
        if (report.Failure is not null)
        {
            return $"not updated. {report.Failure}";
        }

        return $"{report.AddedCount} added, {report.CorrectedCount} corrected, {report.WithdrawnCount} withdrawn.";
    }
}
