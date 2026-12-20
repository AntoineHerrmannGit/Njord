
namespace Njord.Serialization.Generators;

/// <summary>How a type is written on the wire, resolved recursively by <see cref="ShapeResolver"/>.</summary>
internal sealed class Shape
{
    /// <summary>Size of a shape whose size depends on its value.</summary>
    public const int VariableSize = -1;

    private Shape(
        ShapeKind kind,
        string typeName,
        string description,
        int fixedSize,
        int minimumSize,
        PrimitiveType? primitive = null,
        Shape? element = null,
        IReadOnlyList<ShapeMember>? members = null,
        string? converterName = null,
        bool isArray = false)
    {
        Kind = kind;
        TypeName = typeName;
        Description = description;
        FixedSize = fixedSize;
        MinimumSize = minimumSize;
        Primitive = primitive;
        Element = element;
        Members = members ?? [];
        ConverterName = converterName;
        IsArray = isArray;
    }

    public ShapeKind Kind { get; }

    /// <summary>Fully qualified C# name of the type, nullable annotation included.</summary>
    public string TypeName { get; }

    /// <summary>Canonical description of the layout, hashed into the contract fingerprint.</summary>
    public string Description { get; }

    /// <summary>Size in bytes when every value has the same size, otherwise <see cref="VariableSize"/>.</summary>
    public int FixedSize { get; }

    /// <summary>Smallest possible size in bytes, used to bound list counts when reading.</summary>
    public int MinimumSize { get; }

    /// <summary>The primitive written, for <see cref="ShapeKind.Primitive"/> and <see cref="ShapeKind.Enum"/>.</summary>
    public PrimitiveType? Primitive { get; }

    /// <summary>The item of a list, or the value of a nullable.</summary>
    public Shape? Element { get; }

    /// <summary>The members of a composite or a message, in constructor order.</summary>
    public IReadOnlyList<ShapeMember> Members { get; }

    /// <summary>Fully qualified name of the converter, for <see cref="ShapeKind.Converter"/>.</summary>
    public string? ConverterName { get; }

    /// <summary>True for an array, false for an <c>IReadOnlyList&lt;T&gt;</c>.</summary>
    public bool IsArray { get; }

    /// <summary>True when the shape needs generated helper methods to be sized, written and read.</summary>
    public bool NeedsHelpers
        => Kind == ShapeKind.Composite
            || Kind == ShapeKind.List
            || Kind == ShapeKind.NullableValue
            || Kind == ShapeKind.NullableReference;

    /// <summary>Identifier derived from <see cref="TypeName"/>, unique per type, for helper method names.</summary>
    public string Key
        => SymbolNames.ToIdentifier(TypeName);

    public static Shape ForPrimitive(string typeName, PrimitiveType primitive)
        => new(ShapeKind.Primitive, typeName, primitive.MethodSuffix, primitive.Size, primitive.Size, primitive);

    public static Shape ForString(string typeName)
        => new(ShapeKind.String, typeName, "string", VariableSize, 4);

    public static Shape ForNullableString(string typeName)
        => new(ShapeKind.NullableString, typeName, "string?", VariableSize, 4);

    public static Shape ForEnum(string typeName, PrimitiveType underlying)
        => new(ShapeKind.Enum, typeName, $"enum {typeName}:{underlying.MethodSuffix}", underlying.Size, underlying.Size, underlying);

    public static Shape ForNullable(string typeName, Shape value, bool isValueType)
    {
        var kind = isValueType ? ShapeKind.NullableValue : ShapeKind.NullableReference;
        return new Shape(kind, typeName, value.Description + "?", VariableSize, 1, element: value);
    }

    public static Shape ForList(string typeName, Shape item, bool isArray)
        => new(ShapeKind.List, typeName, $"list<{item.Description}>", VariableSize, 4, element: item, isArray: isArray);

    public static Shape ForComposite(string typeName, string metadataName, IReadOnlyList<ShapeMember> members, bool isMessage)
    {
        var kind = isMessage ? ShapeKind.Message : ShapeKind.Composite;
        var memberDescriptions = members.Select(member => member.PropertyName + ":" + member.Shape.Description);
        var description = metadataName + "{" + string.Join(",", memberDescriptions) + "}";
        var isFixed = members.All(member => member.Shape.FixedSize != VariableSize);
        var fixedSize = isFixed ? members.Sum(member => member.Shape.FixedSize) : VariableSize;
        var minimumSize = members.Sum(member => member.Shape.MinimumSize);
        return new Shape(kind, typeName, description, fixedSize, minimumSize, members: members);
    }

    public static Shape ForConverter(string typeName, string converterName)
        => new(ShapeKind.Converter, typeName, "converter " + converterName, VariableSize, 0, converterName: converterName);
}
