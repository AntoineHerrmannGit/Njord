using Njord.Architecture.Tests.Projects;

namespace Njord.Architecture.Tests.Rules;

/// <summary>
/// Allowed references between projects (docs/02-architecture.md §6.3). The business matrix is explicit: adding a
/// reference between two modules is an architecture decision, made here and in the document.
/// </summary>
internal static class LayerDependencyRules
{
    /// <summary>The application contract every project may reference: the pieces of composition (keyed service factory).</summary>
    private const string CompositionProject = "Njord.Composition";

    /// <summary>The process that the Host starts, and ships beside itself.</summary>
    private const string WorkerProject = "Njord.Worker";

    /// <summary>Pure business libraries the presentation layer may reference directly.</summary>
    private static readonly HashSet<string> _pureBusinessLibraries = ["Njord.Analytics"];

    private static readonly Dictionary<string, string[]> _businessReferences = new(StringComparer.Ordinal)
    {
        ["Njord.Optimization"] = ["Njord.Backtest"],
        ["Njord.Backtest"] = ["Njord.Engine", "Njord.Data"],
        ["Njord.Engine"] = ["Njord.Strategies", "Njord.Risk", "Njord.Execution", "Njord.Portfolio", "Njord.Data"],
        ["Njord.Strategies"] = ["Njord.Analytics"],
        ["Njord.Risk"] = ["Njord.Pricing", "Njord.Portfolio"],
        ["Njord.Portfolio"] = ["Njord.Execution"],
        ["Njord.Data"] = ["Njord.Reference"],
    };

    private const string DependencyInjectionAbstractions = "Microsoft.Extensions.DependencyInjection.Abstractions";

    /// <summary>
    /// The only packages of the business modules: each registers its services, bound to its own configuration section,
    /// through an extension class (docs/03-bonnes-pratiques.md §5.1).
    /// </summary>
    private static readonly string[] _businessPackages = [DependencyInjectionAbstractions, "Microsoft.Extensions.Options.ConfigurationExtensions"];

    /// <summary>The application contracts allowed a package, and which: the abstractions of the container, never a container.</summary>
    private static readonly Dictionary<string, string[]> _contractPackages = new(StringComparer.Ordinal)
    {
        [CompositionProject] = [DependencyInjectionAbstractions],
        ["Njord.Plugins.Abstractions"] = [DependencyInjectionAbstractions, "Microsoft.Extensions.Configuration.Abstractions"],
    };

    /// <summary>
    /// Returns why <paramref name="project"/> may not reference the package <paramref name="package"/>, or null if it
    /// may. The domain references none; business modules and application contracts only the abstractions they register
    /// their services with; the other layers any package listed in architecture §14.
    /// </summary>
    public static string? FindPackageViolation(SolutionProject project, string package)
    {
        ArgumentNullException.ThrowIfNull(project);
        string[] allowed;
        if (project.Layer == Layer.Core)
        {
            allowed = [];
        }
        else if (project.Layer == Layer.Business)
        {
            allowed = _businessPackages;
        }
        else if (project.Layer == Layer.ApplicationContracts)
        {
            allowed = _contractPackages.GetValueOrDefault(project.Name, []);
        }
        else
        {
            return null;
        }

        if (allowed.Contains(package, StringComparer.Ordinal))
        {
            return null;
        }

        return $"{project.Layer} may not reference the package {package}";
    }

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
            Layer.Business => target.Layer == Layer.Core || target.Name == CompositionProject || IsAllowedBusinessReference(source.Name, target.Name),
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
    /// or null if it may: only a host does so, to ship a plugin in its <c>plugins/</c> folder, or the Worker it starts.
    /// </summary>
    public static string? FindBuildDependencyViolation(SolutionProject source, SolutionProject target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (source.Layer != Layer.Host)
        {
            return "only a host depends on a project at build time without referencing it";
        }

        return target.IsLoadedDynamically || target.Name == WorkerProject
            ? null
            : $"a host ships only plugins, connectors and the Worker ({target.Name})";
    }

    private static bool IsAllowedBusinessReference(string source, string target)

        => _businessReferences.TryGetValue(source, out var targets) && targets.Contains(target, StringComparer.Ordinal);
}
