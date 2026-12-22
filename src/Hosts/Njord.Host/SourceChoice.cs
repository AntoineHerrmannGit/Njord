using Njord.Domain.MarketData;

namespace Njord.Host;

/// <summary>Chooses the source a command asks: the one it names, or the only one installed.</summary>
internal static class SourceChoice
{
    /// <summary>
    /// Why no source can be chosen, for the user; null, with the <paramref name="source"/>, when one is.
    /// </summary>
    /// <param name="asked">The source named; null when it was left out.</param>
    /// <param name="installed">The sources installed.</param>
    /// <param name="kind">What they provide, such as <c>reference data</c>.</param>
    /// <param name="source">The source chosen.</param>
    public static string? FindRejection(string? asked, IReadOnlyCollection<DataSource> installed, string kind, out DataSource source)
    {
        source = default;
        if (installed.Count == 0)
        {
            return $"No provider of {kind} is installed.";
        }

        var names = string.Join(", ", installed.Select(candidate => candidate.Name).Order(StringComparer.Ordinal));
        if (asked is null)
        {
            if (installed.Count > 1)
            {
                return $"Several providers of {kind} are installed ({names}): name one.";
            }

            source = installed.Single();
            return null;
        }

        if (!DataSource.IsValidName(asked) || !installed.Contains(new DataSource(asked)))
        {
            return $"No provider of {kind} for '{asked}'; installed: {names}.";
        }

        source = new DataSource(asked);
        return null;
    }
}
