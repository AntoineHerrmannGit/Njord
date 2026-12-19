using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>Dependencies are injected by constructor: only hosts resolve services from the container.</summary>
internal sealed class NoServiceLocatorRule : ISourceRule
{
    private static readonly HashSet<string> _resolutionMethods =
        ["GetService", "GetRequiredService", "GetServices", "GetKeyedService", "GetRequiredKeyedService"];

    public bool AppliesTo(SourceFile file)
        => file.RelativePath.StartsWith("src/", StringComparison.Ordinal) && !file.IsHost;

    public IEnumerable<string> Check(SourceFile file)

        => file.Root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(invocation => invocation.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
                _ => null,
            })
            .Where(name => name is not null && _resolutionMethods.Contains(name))
            .Select(name => $"{file.RelativePath}: service locator call {name} (inject by constructor)");
}
