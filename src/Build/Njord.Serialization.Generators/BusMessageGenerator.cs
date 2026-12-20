using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Njord.Serialization.Generators;

/// <summary>
/// Generates the binary serializer of every type marked with <c>[BusMessage]</c>, and the catalog of the messages of
/// the assembly with the fingerprint of their layouts (docs/04-protocole-bus.md).
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class BusMessageGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var messages = context.SyntaxProvider.ForAttributeWithMetadataName(
            KnownNames.BusMessageAttribute,
            static (node, _) => node is TypeDeclarationSyntax,
            static (target, _) => Analyze(target));

        context.RegisterSourceOutput(messages, static (output, message) =>
        {
            foreach (var error in message.Errors)
            {
                output.ReportDiagnostic(error);
            }

            if (message.Source is not null)
            {
                output.AddSource(message.FullName + ".BusMessage.g.cs", message.Source);
            }
        });

        var catalog = messages.Collect().Combine(context.CompilationProvider.Select(static (compilation, _) => compilation.AssemblyName));
        context.RegisterSourceOutput(catalog, static (output, pair) => EmitCatalog(output, pair.Left, pair.Right));

        var converterErrors = context.CompilationProvider.Select(static (compilation, _) => ConverterRegistry.Read(compilation).Errors);
        context.RegisterSourceOutput(converterErrors, static (output, errors) =>
        {
            foreach (var error in errors)
            {
                output.ReportDiagnostic(error);
            }
        });
    }

    #region Message analysis

    private static MessageModel Analyze(GeneratorAttributeSyntaxContext target)
    {
        var type = (INamedTypeSymbol)target.TargetSymbol;
        var declaration = (TypeDeclarationSyntax)target.TargetNode;
        var location = declaration.Identifier.GetLocation();
        var fullName = SymbolNames.FullMetadataName(type);
        var typeId = ReadTypeId(target.Attributes[0]);
        var errors = new List<Diagnostic>();

        var isPartial = declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
        if (!isPartial || type.IsGenericType || type.ContainingType is not null)
        {
            errors.Add(Diagnostic.Create(SerializationDiagnostics.NotPartial, location, type.Name));
        }

        if (typeId == 0)
        {
            errors.Add(Diagnostic.Create(SerializationDiagnostics.InvalidTypeId, location, type.Name));
        }

        var converters = ConverterRegistry.Read(target.SemanticModel.Compilation).Converters;
        var shape = new ShapeResolver(converters).ResolveMessage(type, out var error);
        if (shape is null)
        {
            errors.Add(Diagnostic.Create(SerializationDiagnostics.NotSerializable, location, type.Name, error));
        }

        if (errors.Count > 0 || shape is null)
        {
            return new MessageModel(typeId, fullName, string.Empty, null, errors, location);
        }

        var namespaceName = type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString();
        var source = MessageEmitter.Emit(namespaceName, DeclarationKeywords(declaration), type.Name, typeId, shape);
        return new MessageModel(typeId, fullName, shape.Description, source, errors, location);
    }

    private static int ReadTypeId(AttributeData attribute)
    {
        if (attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is ushort typeId)
        {
            return typeId;
        }

        return 0;
    }

    /// <summary>The keywords of the generated partial declaration, e.g. <c>readonly partial record struct</c>.</summary>
    private static string DeclarationKeywords(TypeDeclarationSyntax declaration)
    {
        var keywords = new List<string>();
        if (declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ReadOnlyKeyword)))
        {
            keywords.Add("readonly");
        }

        keywords.Add("partial");
        if (declaration is RecordDeclarationSyntax record)
        {
            keywords.Add("record");
            if (record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword))
            {
                keywords.Add("struct");
            }
        }
        else
        {
            keywords.Add(declaration.Keyword.ValueText);
        }

        return string.Join(" ", keywords);
    }

    #endregion

    #region Catalog

    private static void EmitCatalog(SourceProductionContext output, ImmutableArray<MessageModel> messages, string? assemblyName)
    {
        var valid = new List<MessageModel>();
        var byTypeId = new Dictionary<int, MessageModel>();
        foreach (var message in messages.Where(message => message.Source is not null).OrderBy(message => message.FullName))
        {
            if (byTypeId.TryGetValue(message.TypeId, out var first))
            {
                output.ReportDiagnostic(Diagnostic.Create(
                    SerializationDiagnostics.DuplicateTypeId, message.Location, message.TypeId, first.FullName, message.FullName));
                continue;
            }

            byTypeId[message.TypeId] = message;
            valid.Add(message);
        }

        if (valid.Count == 0 || assemblyName is null)
        {
            return;
        }

        output.AddSource("BusContractCatalog.g.cs", CatalogEmitter.Emit(assemblyName, valid));
    }

    #endregion
}
