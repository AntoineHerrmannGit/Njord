using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Njord.Architecture.Tests.Sources;

/// <summary>A C# source file of the repository, parsed by Roslyn.</summary>
/// <param name="RelativePath">Path relative to the repository root, with forward slashes.</param>
/// <param name="Root">Syntax root of the file.</param>
internal sealed record SourceFile(string RelativePath, SyntaxNode Root)
{
    /// <summary>File name without extension.</summary>
    public string Name
        => Path.GetFileNameWithoutExtension(RelativePath);

    /// <summary>True when the file belongs to the core or business layer.</summary>
    public bool IsCoreOrBusiness
        => RelativePath.StartsWith("src/Core/Njord.Domain/", StringComparison.Ordinal)
        || RelativePath.StartsWith("src/Modules/", StringComparison.Ordinal);

    /// <summary>True when the file belongs to a host (composition root).</summary>
    public bool IsHost
        => RelativePath.StartsWith("src/Hosts/", StringComparison.Ordinal);

    /// <summary>Parses source text; used by the rule tests to check samples.</summary>
    public static SourceFile Parse(string relativePath, string text)
        => new(relativePath, CSharpSyntaxTree.ParseText(text, path: relativePath).GetRoot());
}
