using Njord.Architecture.Tests.Rules;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Tests;

/// <summary>Runs a source rule against the repository or a sample.</summary>
internal static class SourceRuleAssert
{
    /// <summary>Asserts that no source file of the repository violates the rule.</summary>
    public static void RepositoryComplies(ISourceRule rule)
    {
        var violations = SourceCatalog.All.Where(rule.AppliesTo).SelectMany(rule.Check).ToList();
        ViolationAssert.None(violations);
    }

    /// <summary>Returns the violations found in a sample source.</summary>
    public static IReadOnlyList<string> Violations(ISourceRule rule, string relativePath, string source)
    {
        var file = SourceFile.Parse(relativePath, source);
        return rule.AppliesTo(file) ? rule.Check(file).ToList() : [];
    }
}
