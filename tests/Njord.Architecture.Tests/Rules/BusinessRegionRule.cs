using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>
/// Regions are named after a business capability: technical region names and nested regions are forbidden
/// (docs/03-bonnes-pratiques.md §2.1).
/// </summary>
internal sealed class BusinessRegionRule : ISourceRule
{
    private static readonly HashSet<string> _technicalNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Fields", "Private fields", "Properties", "Public properties", "Constructor", "Constructors",
        "Methods", "Public methods", "Private methods", "Helpers", "Private helpers", "Events",
        "Members", "Public", "Private", "Internal", "Interface implementation", "Overrides", "Constants",
    };

    public bool AppliesTo(SourceFile file)
        => true;

    public IEnumerable<string> Check(SourceFile file)
    {
        var depth = 0;
        foreach (var directive in file.Root.DescendantTrivia(descendIntoTrivia: true).Where(trivia => trivia.IsDirective))
        {
            if (directive.IsKind(SyntaxKind.RegionDirectiveTrivia))
            {
                var name = RegionName(directive);
                if (depth > 0)
                {
                    yield return $"{file.RelativePath}: nested region '{name}'";
                }

                if (name.Length == 0 || _technicalNames.Contains(name))
                {
                    yield return $"{file.RelativePath}: region '{name}' is not named after a business capability";
                }

                depth++;
            }
            else if (directive.IsKind(SyntaxKind.EndRegionDirectiveTrivia))
            {
                depth--;
            }
        }
    }

    private static string RegionName(SyntaxTrivia directive)
    {
        var text = directive.ToString().Trim();
        return text["#region".Length..].Trim();
    }
}
