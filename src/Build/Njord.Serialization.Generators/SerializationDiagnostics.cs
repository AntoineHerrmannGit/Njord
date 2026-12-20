using Microsoft.CodeAnalysis;

namespace Njord.Serialization.Generators;

/// <summary>Errors reported by the bus serializer generator.</summary>
internal static class SerializationDiagnostics
{
    private const string Category = "Njord.Serialization";

    public static readonly DiagnosticDescriptor NotPartial = new(
        "NJS001",
        "Bus message must be a partial top-level type",
        "Bus message '{0}' must be partial, non-generic and not nested",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NotSerializable = new(
        "NJS002",
        "Bus message member is not serializable",
        "Bus message '{0}' cannot be serialized: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidTypeId = new(
        "NJS003",
        "Bus message type identifier must be greater than zero",
        "Bus message '{0}' has type identifier 0; zero means no message type",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicateTypeId = new(
        "NJS004",
        "Bus message type identifier is used twice",
        "Bus message type identifier {0} is used by both '{1}' and '{2}'",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidConverter = new(
        "NJS005",
        "Bus converter must implement IBusConverter<T> once",
        "Bus converter '{0}' must implement IBusConverter<T> for exactly one type",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}
