using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>
/// The <c>=&gt;</c> of an expression-bodied member starts a new indented line: the declaration reads on its own line,
/// the logic below (docs/03-bonnes-pratiques.md §3). Lambdas and switch arms are not member bodies and are not checked.
/// </summary>
internal sealed class ExpressionBodyOnNewLineRule : ISourceRule
{
    public bool AppliesTo(SourceFile file)
        => true;

    public IEnumerable<string> Check(SourceFile file)
        => file.Root.DescendantNodes()
            .OfType<ArrowExpressionClauseSyntax>()
            .Where(IsOnDeclarationLine)
            .Select(clause => $"{file.RelativePath}({Line(clause) + 1}): '=>' must start a new indented line");

    private static bool IsOnDeclarationLine(ArrowExpressionClauseSyntax clause)
    {
        var previousToken = clause.ArrowToken.GetPreviousToken();
        return previousToken.GetLocation().GetLineSpan().EndLinePosition.Line == Line(clause);
    }

    private static int Line(ArrowExpressionClauseSyntax clause)
        => clause.ArrowToken.GetLocation().GetLineSpan().StartLinePosition.Line;
}
