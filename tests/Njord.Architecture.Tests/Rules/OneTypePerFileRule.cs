using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>
/// One file, one type: a file declares at most one top-level type, named after the file. A partial type may span
/// <c>Type.Part.cs</c> files.
/// </summary>
internal sealed class OneTypePerFileRule : ISourceRule
{
    public bool AppliesTo(SourceFile file)
        => true;

    public IEnumerable<string> Check(SourceFile file)
    {
        var types = file.Root.DescendantNodes()
            .Where(node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            .Where(node => node.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .ToList();

        if (types.Count > 1)
        {
            yield return $"{file.RelativePath}: declares {types.Count} types ({string.Join(", ", types.Select(Name))})";
            yield break;
        }

        if (types.Count == 1 && !MatchesFileName(file.Name, types[0]))
        {
            yield return $"{file.RelativePath}: declares {Name(types[0])}, file must be named {Name(types[0])}.cs";
        }
    }

    private static bool MatchesFileName(string fileName, SyntaxNode type)
    {
        var typeName = Name(type);
        var isPartial = type is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword);
        return fileName == typeName || (isPartial && fileName.StartsWith(typeName + ".", StringComparison.Ordinal));
    }

    private static string Name(SyntaxNode type)
        => type switch
        {
            BaseTypeDeclarationSyntax declaration => declaration.Identifier.Text,
            DelegateDeclarationSyntax declaration => declaration.Identifier.Text,
            _ => "?",
        };
}
