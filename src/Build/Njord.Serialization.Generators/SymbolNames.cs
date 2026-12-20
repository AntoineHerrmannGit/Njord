using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Njord.Serialization.Generators;

/// <summary>Names of symbols as written in generated code.</summary>
internal static class SymbolNames
{
    private static readonly SymbolDisplayFormat _fullyQualified = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>Fully qualified C# name, e.g. <c>global::Njord.Domain.Numerics.Price</c>, nullable annotation included.</summary>
    public static string FullyQualified(ITypeSymbol type)
        => type.ToDisplayString(_fullyQualified);

    /// <summary>Namespace-qualified metadata name, e.g. <c>System.Int32</c> or <c>System.Collections.Generic.IReadOnlyList`1</c>.</summary>
    public static string FullMetadataName(ITypeSymbol type)
    {
        var containingNamespace = type.ContainingNamespace;
        if (containingNamespace is null || containingNamespace.IsGlobalNamespace)
        {
            return type.MetadataName;
        }

        return containingNamespace.ToDisplayString() + "." + type.MetadataName;
    }

    /// <summary>A member name usable after <c>value.</c>, escaped when it is a keyword.</summary>
    public static string Escape(string name)
    {
        if (SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None)
        {
            return "@" + name;
        }

        return name;
    }

    /// <summary>A C# identifier derived from a type name, distinct for distinct type names.</summary>
    public static string ToIdentifier(string typeName)
    {
        var builder = new StringBuilder();
        var name = typeName.Replace("global::", string.Empty);
        foreach (var character in name)
        {
            switch (character)
            {
                case '?':
                    builder.Append("_N");
                    break;
                case '[':
                    builder.Append("_A");
                    break;
                case ']':
                    break;
                case '<':
                    builder.Append("_L");
                    break;
                case '>':
                    builder.Append("_R");
                    break;
                case ',':
                    builder.Append("_C");
                    break;
                default:
                    builder.Append(char.IsLetterOrDigit(character) ? character : '_');
                    break;
            }
        }

        return builder.ToString();
    }
}
