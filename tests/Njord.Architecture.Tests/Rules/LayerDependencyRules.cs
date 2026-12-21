using Njord.Architecture.Tests.Projects;

namespace Njord.Architecture.Tests.Rules;

/// <summary>
/// Allowed references between projects (docs/02-architecture.md §6.3). The business matrix is explicit: adding a
/// reference between two modules is an architecture decision, made here and in the document.
/// </summary>
internal static class LayerDependencyRules
{
    /// <summary>Pure business libraries the presentation layer may reference directly.</summary>
    private static readonly HashSet<string> _pureBusinessLibraries = ["Njord.Analytics"];

    private static readonly Dictionary<string, string[]> _businessReferences = new(StringComparer.Ordinal)
    {
        ["Njord.Optimization"] = ["Njord.Backtest"],
        ["Njord.Backtest"] = ["Njord.Engine", "Njord.Data"],
        ["Njord.Engine"] = ["Njord.Strategy", "Njord.Risk", "Njord.Execution", "Njord.Data"],
        ["Njord.Strategy"] = ["Njord.Analytics"],
        ["Njord.Risk"] = ["Njord.Pricing"],
        ["Njord.Data"] = ["Njord.Reference"],
    };

    /// <summary>Layers whose projects may not reference any NuGet package.</summary>
    public static bool ForbidsPackages(Layer layer)
        => layer is Layer.Core or Layer.Business or Layer.ApplicationContracts;

    /// <summary>Returns why <paramref name="source"/> may not reference <paramref name="target"/>, or null if it may.</summary>
    public static string? FindViolation(SolutionProject source, SolutionProject target)
    {
        if (target.Layer == Layer.Host)
        {
            return "a host is never referenced";
        }

        if (target.Layer == Layer.BuildTool)
        {
            return "a build tool is referenced only as an analyzer";
        }

        if (target.IsLoadedDynamically)
        {
            return "plugins and connectors are loaded at runtime, never referenced";
        }

        var allowed = source.Layer switch
        {
            Layer.Core => false,
            Layer.ApplicationContracts => target.Layer is Layer.Core or Layer.ApplicationContracts,
            Layer.Business => target.Layer == Layer.Core || IsAllowedBusinessReference(source.Name, target.Name),
            Layer.Technical => target.Layer is Layer.Core or Layer.ApplicationContracts or Layer.Business or Layer.Technical,
            Layer.Presentation => target.Layer is Layer.Core or Layer.ApplicationContracts or Layer.Technical or Layer.Presentation
                || (target.Layer == Layer.Business && _pureBusinessLibraries.Contains(target.Name)),
            Layer.Host => true,
            _ => false,
        };

        return allowed ? null : $"{source.Layer} may not reference {target.Layer} ({target.Name})";
    }

    /// <summary>Returns why <paramref name="source"/> may not use <paramref name="target"/> as an analyzer, or null if it may.</summary>
    public static string? FindAnalyzerViolation(SolutionProject source, SolutionProject target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        return target.Layer == Layer.BuildTool ? null : $"only a build tool can be an analyzer ({target.Name})";
    }

    /// <summary>
    /// Returns why <paramref name="source"/> may not be built after <paramref name="target"/> without referencing it,
    /// or null if it may: only a host does so, to ship a plugin in its <c>plugins/</c> folder.
    /// </summary>
    public static string? FindBuildDependencyViolation(SolutionProject source, SolutionProject target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (source.Layer != Layer.Host)
        {
            return "only a host depends on a project at build time without referencing it";
        }

        return target.IsLoadedDynamically ? null : $"a host ships only plugins and connectors ({target.Name})";
    }

    private static bool IsAllowedBusinessReference(string source, string target)

        => _businessReferences.TryGetValue(source, out var targets) && targets.Contains(target, StringComparer.Ordinal);
}
