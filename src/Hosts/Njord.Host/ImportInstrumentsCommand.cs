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

    /// <summary>True when <paramref name="args"/> ask for this command rather than for the Host.</summary>
    public static bool IsAsked(string[] args)
        => args.Length > 0 && args[0] == Name;

    /// <summary>Runs the command.</summary>
    /// <returns><see cref="Succeeded"/>, <see cref="Incomplete"/> when a request failed or an instrument was refused, or <see cref="Misused"/>.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        var arguments = ReferenceCommandArguments.TryRead(args, "<symbol or family>... (EQ:AAPL.US, FUT:ES, OPT:SPXW)", out var misuse);
        if (arguments is null)
        {
            await output.WriteLineAsync(misuse).ConfigureAwait(false);
            return Misused;
        }

        using var host = HostComposition.CreateBuilder(arguments.HostArguments).Build();
        var (import, day) = HostComposition.ImportOf(host);
        var rejection = SourceChoice.FindRejection(arguments.Source, import.Sources, "reference data", out var source);
        if (rejection is not null)
        {
            await LeftOutPluginWriter.WriteAsync(rejection, host, output).ConfigureAwait(false);
            return Misused;
        }

        var complete = true;
        foreach (var request in arguments.Requests)
        {
            var report = await import.ImportAsync(request, source, day, cancellationToken).ConfigureAwait(false);
            await ImportReportWriter.WriteAsync(request, report, output).ConfigureAwait(false);
            complete = complete && report.IsComplete;
        }

        return complete ? Succeeded : Incomplete;
    }
}
