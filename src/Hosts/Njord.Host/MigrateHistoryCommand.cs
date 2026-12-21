using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Njord.Data.History;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Host;

/// <summary>
/// <c>Njord.Host migrate-history --to &lt;folder&gt;</c>: copies the whole market data history of the data folder of
/// the configuration to another folder, every version included, then stops; the Host itself does not start. The source
/// is only read. Running it again copies only what is missing, so it completes an interrupted copy, or one overtaken by
/// days a running Host stored meanwhile. The configuration is then pointed at the new folder by hand.
/// </summary>
internal static class MigrateHistoryCommand
{
    public const string Name = "migrate-history";

    public const int Succeeded = 0;
    public const int LeftOut = 1;
    public const int Misused = 2;

    private const string TargetOption = "--to";

    /// <summary>True when <paramref name="args"/> ask for this command rather than for the Host.</summary>
    public static bool IsAsked(string[] args)
        => args.Length > 0 && args[0] == Name;

    /// <summary>Runs the command; the other arguments configure the Host as usual, e.g. <c>--Njord:Data:Folder=…</c>.</summary>
    /// <returns><see cref="Succeeded"/>, <see cref="LeftOut"/> when versions were left out, or <see cref="Misused"/>.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        var targetIndex = Array.IndexOf(args, TargetOption);
        if (targetIndex < 1 || targetIndex + 1 >= args.Length || string.IsNullOrWhiteSpace(args[targetIndex + 1]))
        {
            await output.WriteLineAsync($"Usage: Njord.Host {Name} {TargetOption} <folder>").ConfigureAwait(false);
            return Misused;
        }

        var targetFolder = Path.GetFullPath(args[targetIndex + 1]);
        var hostArgs = args.Where((_, index) => index != 0 && index != targetIndex && index != targetIndex + 1).ToArray();
        using var host = HostComposition.CreateBuilder(hostArgs).Build();
        var sourceFolder = Path.GetFullPath(host.Services.GetRequiredService<IOptions<DataOptions>>().Value.FolderOrDefault());
        if (string.Equals(sourceFolder.TrimEnd(Path.DirectorySeparatorChar), targetFolder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            await output.WriteLineAsync($"The target '{targetFolder}' is the data folder itself.").ConfigureAwait(false);
            return Misused;
        }

        if (!Directory.Exists(sourceFolder))
        {
            await output.WriteLineAsync($"The data folder '{sourceFolder}' does not exist: nothing to copy.").ConfigureAwait(false);
            return Misused;
        }

        await output.WriteLineAsync($"Copying the history of '{sourceFolder}' to '{targetFolder}'.").ConfigureAwait(false);
        var source = host.Services.GetRequiredService<IMarketDataStore>();
        var target = new ParquetMarketDataStore(new LocalDiskBackend(targetFolder));
        var copied = await new HistoryMigration(source, target)
            .CopyAllAsync(series => output.WriteLine(Describe(series)), cancellationToken)
            .ConfigureAwait(false);
        return await ReportAsync(copied, output).ConfigureAwait(false);
    }

    private static string Describe(MigratedSeries series)
        => $"{series.Series}: {series.CopiedVersions} copied, {series.PresentVersions} already there, "
            + $"{series.ConflictingVersions} left out.";

    private static async Task<int> ReportAsync(IReadOnlyList<MigratedSeries> copied, TextWriter output)
    {
        var leftOut = copied.Sum(series => series.ConflictingVersions);
        var summary = $"{copied.Count} series, {copied.Sum(series => series.CopiedVersions)} versions copied, "
            + $"{copied.Sum(series => series.PresentVersions)} already there, {leftOut} left out.";
        await output.WriteLineAsync(summary).ConfigureAwait(false);
        if (leftOut > 0)
        {
            await output.WriteLineAsync(
                "Versions were left out: the target holds newer versions of their days that the source lacks.").ConfigureAwait(false);
            return LeftOut;
        }

        return Succeeded;
    }
}
