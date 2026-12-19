using Microsoft.CodeAnalysis.CSharp.Syntax;
using Njord.Architecture.Tests.Sources;

namespace Njord.Architecture.Tests.Rules;

/// <summary>No nested type: every type lives in its own file.</summary>
internal sealed class NoNestedTypeRule : ISourceRule
{
    public bool AppliesTo(SourceFile file)
        => true;

    public IEnumerable<string> Check(SourceFile file)

        => file.Root.DescendantNodes()
            .Where(node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            .Where(node => node.Parent is TypeDeclarationSyntax)
            .Select(node => $"{file.RelativePath}: nested type in {((TypeDeclarationSyntax)node.Parent!).Identifier.Text}");
}
