using Njord.Domain.MarketData;
using Njord.Reference;

namespace Njord.Host;

/// <summary>
/// <c>Njord.Host import-instruments [--source &lt;source&gt;] &lt;symbol or family&gt;…</c>: imports instruments from a
/// provider of reference data into the reference of the data folder, then stops; the Host itself does not start. Each
/// argument is a Njord symbol, such as <c>EQ:AAPL.US</c>, or a family, such as <c>FUT:ES</c> or <c>OPT:SPXW</c>. The
/// source may be left out when a single provider is installed. Instruments already known are completed, never replaced.
/// </summary>
internal static class ImportInstrumentsCommand
{
    public const string Name = "import-instruments";

    public const int Succeeded = 0;
    public const int Incomplete = 1;
    public const int Misused = 2;

    private const string SourceOption = "--source";

    /// <summary>True when <paramref name="args"/> ask for this command rather than for the Host.</summary>
    public static bool IsAsked(string[] args)
        => args.Length > 0 && args[0] == Name;

    /// <summary>
    /// Runs the command; the arguments starting with <c>--</c> other than <c>--source</c> configure the Host as usual,
    /// e.g. <c>--Njord:Data:Folder=…</c>.
    /// </summary>
    /// <returns><see cref="Succeeded"/>, <see cref="Incomplete"/> when a request failed or an instrument was refused, or <see cref="Misused"/>.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        var sourceIndex = Array.IndexOf(args, SourceOption);
        if (sourceIndex >= 0 && (sourceIndex + 1 >= args.Length || !DataSource.IsValidName(args[sourceIndex + 1])))
        {
            await output.WriteLineAsync($"{SourceOption} needs the name of a source, such as MASSIVE.").ConfigureAwait(false);
            return Misused;
        }

        var requests = new List<string>();
        var hostArgs = new List<string>();
        for (var index = 1; index < args.Length; index++)
        {
            if (sourceIndex >= 0 && (index == sourceIndex || index == sourceIndex + 1))
            {
                continue;
            }

            if (args[index].StartsWith("--", StringComparison.Ordinal))
            {
                hostArgs.Add(args[index]);
            }
            else
            {
                requests.Add(args[index]);
            }
        }

        if (requests.Count == 0)
        {
            await output.WriteLineAsync($"Usage: Njord.Host {Name} [{SourceOption} <source>] <symbol or family>... (EQ:AAPL.US, FUT:ES, OPT:SPXW)").ConfigureAwait(false);
            return Misused;
        }

        using var host = HostComposition.CreateBuilder([.. hostArgs]).Build();
        var (import, day) = HostComposition.ImportOf(host);
        var source = await ChooseSourceAsync(import, sourceIndex >= 0 ? args[sourceIndex + 1] : null, output).ConfigureAwait(false);
        if (source is null)
        {
            foreach (var failure in HostComposition.PluginFailuresOf(host))
            {
                await output.WriteLineAsync($"Plugin left out: {failure.Folder}: {failure.Reason}").ConfigureAwait(false);
            }

            return Misused;
        }

        var complete = true;
        foreach (var request in requests)
        {
            var report = await import.ImportAsync(request, source.Value, day, cancellationToken).ConfigureAwait(false);
            await ImportReportWriter.WriteAsync(request, report, output).ConfigureAwait(false);
            complete = complete && report.IsComplete;
        }

        return complete ? Succeeded : Incomplete;
    }

    private static async Task<DataSource?> ChooseSourceAsync(InstrumentImport import, string? asked, TextWriter output)
    {
        var sources = string.Join(", ", import.Sources.Select(source => source.Name).Order(StringComparer.Ordinal));
        if (asked is not null)
        {
            var source = new DataSource(asked);
            if (import.Sources.Contains(source))
            {
                return source;
            }

            await output.WriteLineAsync($"No provider of reference data for {asked}; installed: {(sources.Length == 0 ? "none" : sources)}.").ConfigureAwait(false);
            return null;
        }

        if (import.Sources.Count == 1)
        {
            return import.Sources.Single();
        }

        var reason = import.Sources.Count == 0 ? "no provider of reference data is installed" : $"several are installed ({sources}): choose one with {SourceOption}";
        await output.WriteLineAsync($"Cannot import: {reason}.").ConfigureAwait(false);
        return null;
    }
}
