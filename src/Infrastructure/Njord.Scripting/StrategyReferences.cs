using Microsoft.CodeAnalysis;
using Njord.Analytics.Indicators;
using Njord.Domain.Time;
using Njord.Strategies;

namespace Njord.Scripting;

/// <summary>
/// What the code of a strategy can use: .NET, and of Njord only the domain, the indicators and the strategies. Neither
/// the connectors nor the engine can be named.
/// </summary>
internal static class StrategyReferences
{
    private static readonly string[] _frameworkPrefixes = ["System.", "Microsoft.Win32."];
    private static readonly string[] _frameworkNames = ["System", "Microsoft.CSharp", "mscorlib", "netstandard"];

    /// <summary>Finds the assemblies of the process; slow, to keep once done.</summary>
    /// <exception cref="InvalidOperationException">The process does not run from files.</exception>
    public static IReadOnlyList<MetadataReference> Find()
    {
        var known = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        if (string.IsNullOrEmpty(known))
        {
            throw new InvalidOperationException("The assemblies of .NET are not found: strategies cannot be compiled by an application shipped as a single file.");
        }

        var framework = known.Split(Path.PathSeparator).Where(IsPartOfFramework);
        var njord = new[] { typeof(Timestamp), typeof(Indicator), typeof(Strategy) }.Select(type => type.Assembly.Location);
        return framework.Concat(njord).Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToList();
    }

    private static bool IsPartOfFramework(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return _frameworkNames.Contains(name) || _frameworkPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
    }
}
