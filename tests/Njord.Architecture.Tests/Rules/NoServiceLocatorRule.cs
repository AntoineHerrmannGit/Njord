using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>
/// Dependencies are injected by constructor (docs/03-bonnes-pratiques.md §5.1): only the composition touches the
/// container. Composition is the extension classes of each project (<c>*ServiceCollectionExtensions</c>) and the
/// composition classes of the hosts (<c>*Composition</c>); anywhere else, no service is resolved or created from the
/// container, and no <see cref="IServiceProvider"/> is passed around.
/// </summary>
internal sealed class NoServiceLocatorRule : ISourceRule
{
    private static readonly HashSet<string> _resolutionMethods =
        ["GetService", "GetRequiredService", "GetServices", "GetKeyedService", "GetRequiredKeyedService", "CreateInstance"];

    private static readonly HashSet<string> _containerTypes = ["IServiceProvider", "ActivatorUtilities"];

    public bool AppliesTo(SourceFile file)
        => file.RelativePath.StartsWith("src/", StringComparison.Ordinal) && !IsComposition(file);

    public IEnumerable<string> Check(SourceFile file)
    {
        var resolutions = file.Root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(invocation => invocation.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
                _ => null,
            })
            .Where(name => name is not null && _resolutionMethods.Contains(name))
            .Select(name => $"{file.RelativePath}: service locator call {name} (inject by constructor)");
        var containers = file.Root.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Select(identifier => identifier.Identifier.Text)
            .Where(_containerTypes.Contains)
            .Select(name => $"{file.RelativePath}: {name} outside the composition (inject the services themselves)");
        return resolutions.Concat(containers);
    }

    private static bool IsComposition(SourceFile file)
    {
        if (file.Name.EndsWith("ServiceCollectionExtensions", StringComparison.Ordinal))
        {
            return true;
        }

        return file.IsHost && file.Name.EndsWith("Composition", StringComparison.Ordinal);
    }
}
