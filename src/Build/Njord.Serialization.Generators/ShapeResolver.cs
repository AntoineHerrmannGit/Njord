using Microsoft.CodeAnalysis;

namespace Njord.Serialization.Generators;

/// <summary>
/// Resolves how a type is written, recursively: primitives, strings, enums, nullables, lists, other messages,
/// registered converters, and any other type rebuilt from a public constructor whose parameters match its public
/// properties.
/// </summary>
internal sealed class ShapeResolver
{
    private readonly IReadOnlyDictionary<ITypeSymbol, string> _converters;
    private readonly HashSet<ITypeSymbol> _visiting = new(SymbolEqualityComparer.Default);

    /// <param name="converters">Converter fully qualified names, by converted type.</param>
    public ShapeResolver(IReadOnlyDictionary<ITypeSymbol, string> converters)
    {
        _converters = converters;
    }

    #region Type resolution

    /// <summary>Resolves the members of a message itself; null with an error if one is not serializable.</summary>
    public Shape? ResolveMessage(INamedTypeSymbol message, out string error)
        => ResolveComposite(message, isMessage: true, out error);

    /// <summary>Resolves how <paramref name="type"/> is written; null with an error if it is not serializable.</summary>
    public Shape? Resolve(ITypeSymbol type, out string error)
    {
        error = string.Empty;
        var typeName = SymbolNames.FullyQualified(type);

        if (type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated)
        {
            var nonNullable = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
            if (nonNullable.SpecialType == SpecialType.System_String)
            {
                return Shape.ForNullableString(typeName);
            }

            var value = Resolve(nonNullable, out error);
            return value is null ? null : Shape.ForNullable(typeName, value, isValueType: false);
        }

        if (_converters.TryGetValue(type, out var converterName))
        {
            return Shape.ForConverter(typeName, converterName);
        }

        if (type.SpecialType == SpecialType.System_String)
        {
            return Shape.ForString(typeName);
        }

        var primitive = PrimitiveTypes.Find(SymbolNames.FullMetadataName(type));
        if (primitive is not null)
        {
            return Shape.ForPrimitive(typeName, primitive);
        }

        if (type is INamedTypeSymbol enumType && enumType.TypeKind == TypeKind.Enum)
        {
            return ResolveEnum(enumType, typeName, out error);
        }

        if (type is INamedTypeSymbol nullable && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            var value = Resolve(nullable.TypeArguments[0], out error);
            return value is null ? null : Shape.ForNullable(typeName, value, isValueType: true);
        }

        if (type is IArrayTypeSymbol array)
        {
            return ResolveArray(array, typeName, out error);
        }

        if (type is INamedTypeSymbol list && SymbolNames.FullMetadataName(list.OriginalDefinition) == KnownNames.ReadOnlyListInterface)
        {
            var item = Resolve(list.TypeArguments[0], out error);
            return item is null ? null : Shape.ForList(typeName, item, isArray: false);
        }

        if (type is INamedTypeSymbol named && IsSupportedComposite(named))
        {
            return ResolveComposite(named, IsMessage(named), out error);
        }

        error = $"type '{typeName}' is not serializable: use a primitive, a string, an enum, a nullable, an array, an IReadOnlyList<T>, a record or struct, or register an IBusConverter<T>";
        return null;
    }

    /// <summary>True when the type is marked with <c>[BusMessage]</c>.</summary>
    public static bool IsMessage(ITypeSymbol type)
        => type.GetAttributes().Any(attribute => attribute.AttributeClass is not null
            && SymbolNames.FullMetadataName(attribute.AttributeClass) == KnownNames.BusMessageAttribute);

    private static Shape? ResolveEnum(INamedTypeSymbol enumType, string typeName, out string error)
    {
        error = string.Empty;
        var underlying = enumType.EnumUnderlyingType;
        var primitive = underlying is null ? null : PrimitiveTypes.Find(SymbolNames.FullMetadataName(underlying));
        if (primitive is null)
        {
            error = $"enum '{typeName}' has no supported underlying type";
            return null;
        }

        return Shape.ForEnum(typeName, primitive);
    }

    private Shape? ResolveArray(IArrayTypeSymbol array, string typeName, out string error)
    {
        if (array.Rank != 1)
        {
            error = $"multi-dimensional array '{typeName}' is not serializable";
            return null;
        }

        var item = Resolve(array.ElementType, out error);
        return item is null ? null : Shape.ForList(typeName, item, isArray: true);
    }

    #endregion

    #region Composite decomposition

    private static bool IsSupportedComposite(INamedTypeSymbol type)
        => (type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Struct)
            && !type.IsAbstract
            && !type.IsStatic
            && type.SpecialType != SpecialType.System_Object;

    private Shape? ResolveComposite(INamedTypeSymbol type, bool isMessage, out string error)
    {
        var typeName = SymbolNames.FullyQualified(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
        if (!_visiting.Add(type))
        {
            error = $"type '{typeName}' contains itself";
            return null;
        }

        try
        {
            var constructor = FindConstructor(type);
            if (constructor is null)
            {
                error = $"type '{typeName}' has no public constructor whose parameters all match public properties; register an IBusConverter<T> for it";
                return null;
            }

            var members = new List<ShapeMember>();
            foreach (var parameter in constructor.Parameters)
            {
                var property = FindProperty(type, parameter)!;
                var shape = Resolve(parameter.Type, out error);
                if (shape is null)
                {
                    error = $"{type.Name}.{property.Name}: {error}";
                    return null;
                }

                members.Add(new ShapeMember(property.Name, shape));
            }

            error = string.Empty;
            return Shape.ForComposite(typeName, SymbolNames.FullMetadataName(type), members, isMessage);
        }
        finally
        {
            _visiting.Remove(type);
        }
    }

    /// <summary>
    /// The public constructor with the most parameters whose parameters all match public properties. A constructor
    /// without parameters is accepted only for a type without public properties, so that no state is silently lost.
    /// </summary>
    private static IMethodSymbol? FindConstructor(INamedTypeSymbol type)
    {
        var candidates = type.InstanceConstructors
            .Where(constructor => constructor.DeclaredAccessibility == Accessibility.Public)
            .OrderByDescending(constructor => constructor.Parameters.Length);
        foreach (var constructor in candidates)
        {
            if (constructor.Parameters.Length == 0)
            {
                return PublicProperties(type).Any() ? null : constructor;
            }

            if (constructor.Parameters.All(parameter => FindProperty(type, parameter) is not null))
            {
                return constructor;
            }
        }

        return null;
    }

    private static IPropertySymbol? FindProperty(INamedTypeSymbol type, IParameterSymbol parameter)
        => PublicProperties(type).FirstOrDefault(property =>
            string.Equals(property.Name, parameter.Name, StringComparison.OrdinalIgnoreCase)
            && SymbolEqualityComparer.Default.Equals(property.Type, parameter.Type));

    private static IEnumerable<IPropertySymbol> PublicProperties(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                var isReadable = property.GetMethod is not null && property.GetMethod.DeclaredAccessibility == Accessibility.Public;
                if (!property.IsStatic && !property.IsIndexer && property.DeclaredAccessibility == Accessibility.Public && isReadable
                    && property.Name != "EqualityContract")
                {
                    yield return property;
                }
            }
        }
    }

    #endregion
}
