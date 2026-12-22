using Njord.Data.Rates;

namespace Njord.Host;

/// <summary>
/// <c>Njord.Host update-rate-curves [--whole-history] [&lt;curve&gt;…]</c>: downloads the rate curves named, such as
/// <c>EUR.ALL.ECB</c>, or all of them, into the data folder, then stops; the Host itself does not start. The first time,
/// the whole history is downloaded; then only the days missing, unless <c>--whole-history</c> asks for all of them again,
/// to notice old revisions. The other arguments starting with <c>--</c> configure the Host as usual.
/// </summary>
internal static class UpdateRateCurvesCommand
{
    public const string Name = "update-rate-curves";

    public const int Succeeded = 0;
    public const int Incomplete = 1;
    public const int Misused = 2;

    private const string WholeHistoryOption = "--whole-history";

    /// <summary>True when <paramref name="args"/> ask for this command rather than for the Host.</summary>
    public static bool IsAsked(string[] args)
        => args.Length > 0 && args[0] == Name;

    /// <summary>Runs the command.</summary>
    /// <returns><see cref="Succeeded"/>, <see cref="Incomplete"/> when a curve could not be updated, or <see cref="Misused"/>.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        var arguments = args.Skip(1).ToList();
        var wholeHistory = arguments.Remove(WholeHistoryOption);
        var hostArguments = arguments.Where(argument => argument.StartsWith("--", StringComparison.Ordinal)).ToArray();
        var names = arguments.Except(hostArguments).ToList();

        using var host = HostComposition.CreateBuilder(hostArguments).Build();
        var update = HostComposition.RateCurvesOf(host);
        var curves = names.Count == 0 ? update.Curves : FindCurves(names, update.Curves, out names);
        if (names.Count > 0 || curves.Count == 0)
        {
            var rejection = $"Unknown curve: {string.Join(", ", names)}. Known curves: {string.Join(", ", update.Curves)}.";
            await LeftOutPluginWriter.WriteAsync(names.Count > 0 ? rejection : "No provider of rate curves.", host, output).ConfigureAwait(false);
            return Misused;
        }

        var complete = true;
        foreach (var curve in curves)
        {
            var report = await update.UpdateAsync(curve, wholeHistory, cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync($"{curve}: {Describe(report)}").ConfigureAwait(false);
            complete = complete && report.Failure is null;
        }

        return complete ? Succeeded : Incomplete;
    }

    /// <summary>The curves of <paramref name="names"/> among those known, once each, and the names that are none of them.</summary>
    private static List<RateCurveId> FindCurves(List<string> names, IReadOnlyList<RateCurveId> known, out List<string> unknown)
    {
        unknown = names.Where(name => !known.Any(curve => curve.ToString() == name)).ToList();
        return known.Where(curve => names.Contains(curve.ToString())).ToList();
    }

    private static string Describe(RateCurveUpdateReport report)
    {
        if (report.Failure is not null)
        {
            return $"not updated. {report.Failure}";
        }

        return $"{report.AddedCount} days added, {report.RevisedCount} revised, up to {report.LastDay:yyyy-MM-dd}.";
    }
}
