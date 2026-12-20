using Microsoft.CodeAnalysis;

namespace Njord.Serialization.Generators;

/// <summary>The converters registered with <c>[assembly: BusConverter(typeof(…))]</c> in a compilation.</summary>
internal sealed class ConverterRegistry
{
    private ConverterRegistry(Dictionary<ITypeSymbol, string> converters, List<Diagnostic> errors)
    {
        Converters = converters;
        Errors = errors;
    }

    /// <summary>Fully qualified converter names, by converted type.</summary>
    public IReadOnlyDictionary<ITypeSymbol, string> Converters { get; }

    /// <summary>Registrations that are not valid converters.</summary>
    public IReadOnlyList<Diagnostic> Errors { get; }

    public static ConverterRegistry Read(Compilation compilation)
    {
        var converters = new Dictionary<ITypeSymbol, string>(SymbolEqualityComparer.Default);
        var errors = new List<Diagnostic>();
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass is null
                || SymbolNames.FullMetadataName(attribute.AttributeClass) != KnownNames.BusConverterAttribute
                || attribute.ConstructorArguments.Length != 1)
            {
                continue;
            }

            var converter = attribute.ConstructorArguments[0].Value as INamedTypeSymbol;
            var interfaces = new List<INamedTypeSymbol>();
            if (converter is not null)
            {
                interfaces = converter.AllInterfaces
                    .Where(candidate => SymbolNames.FullMetadataName(candidate.OriginalDefinition) == KnownNames.BusConverterInterface)
                    .ToList();
            }

            if (converter is null || interfaces.Count != 1)
            {
                var location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? Location.None;
                var name = converter?.Name ?? "?";
                errors.Add(Diagnostic.Create(SerializationDiagnostics.InvalidConverter, location, name));
                continue;
            }

            converters[interfaces[0].TypeArguments[0]] = SymbolNames.FullyQualified(converter);
        }

        return new ConverterRegistry(converters, errors);
    }
}
