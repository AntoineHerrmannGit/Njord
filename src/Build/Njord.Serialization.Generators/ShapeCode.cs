
namespace Njord.Serialization.Generators;

/// <summary>C# expressions and statements that size, write and read a value of a given shape.</summary>
internal static class ShapeCode
{
    private const string Size = KnownNames.Namespace + ".BusSize";

    /// <summary>An <c>int</c> expression: the serialized size of <paramref name="value"/>.</summary>
    public static string SizeOf(Shape shape, string value)
    {
        switch (shape.Kind)
        {
            case ShapeKind.Primitive:
            case ShapeKind.Enum:
                return $"{Size}.{shape.Primitive!.SizeConstant}";
            case ShapeKind.String:
                return $"{Size}.OfString({value})";
            case ShapeKind.NullableString:
                return $"{Size}.OfNullableString({value})";
            case ShapeKind.Message:
                return $"{value}.GetSerializedSize()";
            case ShapeKind.Converter:
                return $"{shape.ConverterName}.GetSerializedSize({value})";
            case ShapeKind.Composite when shape.FixedSize != Shape.VariableSize:
                return shape.FixedSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
            default:
                return $"SizeOf_{shape.Key}({value})";
        }
    }

    /// <summary>A statement writing <paramref name="value"/> with <c>writer</c>.</summary>
    public static string Write(Shape shape, string value)
    {
        switch (shape.Kind)
        {
            case ShapeKind.Primitive:
                return $"writer.Write{shape.Primitive!.MethodSuffix}({value});";
            case ShapeKind.Enum:
                return $"writer.Write{shape.Primitive!.MethodSuffix}(({UnderlyingType(shape)}){value});";
            case ShapeKind.String:
                return $"writer.WriteString({value});";
            case ShapeKind.NullableString:
                return $"writer.WriteNullableString({value});";
            case ShapeKind.Message:
                return $"{value}.Write(ref writer);";
            case ShapeKind.Converter:
                return $"{shape.ConverterName}.Write(ref writer, {value});";
            default:
                return $"Write_{shape.Key}(ref writer, {value});";
        }
    }

    /// <summary>An expression reading a value with <c>reader</c>.</summary>
    public static string Read(Shape shape)
    {
        switch (shape.Kind)
        {
            case ShapeKind.Primitive:
                return $"reader.Read{shape.Primitive!.MethodSuffix}()";
            case ShapeKind.Enum:
                return $"({shape.TypeName})reader.Read{shape.Primitive!.MethodSuffix}()";
            case ShapeKind.String:
                return "reader.ReadString()";
            case ShapeKind.NullableString:
                return "reader.ReadNullableString()";
            case ShapeKind.Message:
                return $"{shape.TypeName}.Read(ref reader)";
            case ShapeKind.Converter:
                return $"{shape.ConverterName}.Read(ref reader)";
            default:
                return $"Read_{shape.Key}(ref reader)";
        }
    }

    /// <summary>The arguments of a constructor call reading every member, one per line.</summary>
    public static string ReadArguments(Shape composite, string indent)
    {
        var arguments = composite.Members.Select(member => indent + Read(member.Shape));
        return string.Join(",\n", arguments);
    }

    /// <summary>The sum of the sizes of every member of <paramref name="value"/>.</summary>
    public static string SumOfMemberSizes(Shape composite, string value, string indent)
    {
        if (composite.Members.Count == 0)
        {
            return "0";
        }

        var terms = composite.Members.Select(member => SizeOf(member.Shape, value + "." + SymbolNames.Escape(member.PropertyName)));
        return string.Join("\n" + indent + "+ ", terms);
    }

    private static string UnderlyingType(Shape enumShape)
        => enumShape.Primitive!.MethodSuffix switch
        {
            "Byte" => "byte",
            "SByte" => "sbyte",
            "Int16" => "short",
            "UInt16" => "ushort",
            "Int32" => "int",
            "UInt32" => "uint",
            "Int64" => "long",
            "UInt64" => "ulong",
            _ => throw new InvalidOperationException("Unsupported enum underlying type " + enumShape.Primitive.MethodSuffix),
        };
}
