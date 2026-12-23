using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Strategies.Compilation;

namespace Njord.Scripting;

/// <summary>
/// Finds where a strategy asks the system what time it is: in a backtest, the answer would be that of today. It looks at
/// what the names mean, not at how they are written. It is a safeguard against a mistake, not against an author who
/// wants to get round it.
/// </summary>
internal static class SystemClockFinder
{
    private static readonly HashSet<string> _forbidden =
    [
        "System.DateTime.Now",
        "System.DateTime.UtcNow",
        "System.DateTime.Today",
        "System.DateTimeOffset.Now",
        "System.DateTimeOffset.UtcNow",
        "System.TimeProvider.System",
    ];

    /// <summary>Finds every reading of the clock in <paramref name="compilation"/>.</summary>
    public static IEnumerable<CodeProblem> Find(CSharpCompilation compilation, CancellationToken cancellationToken)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var name in tree.GetRoot(cancellationToken).DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (model.GetSymbolInfo(name, cancellationToken).Symbol is not IPropertySymbol property)
                {
                    continue;
                }

                var fullName = $"{property.ContainingType.ToDisplayString()}.{property.Name}";
                if (_forbidden.Contains(fullName))
                {
                    yield return CodeProblems.At(
                        name.GetLocation(),
                        CodeProblemCodes.SystemClock,
                        $"{property.ContainingType.Name}.{property.Name} reads the clock of the system, which a backtest cannot replay: use Clock.Now.");
                }
            }
        }
    }
}
