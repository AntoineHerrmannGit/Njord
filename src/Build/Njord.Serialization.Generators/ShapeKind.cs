namespace Njord.Serialization.Generators;

/// <summary>How a type is written on the wire.</summary>
internal enum ShapeKind
{
    /// <summary>Written by one <c>BusWriter</c> method.</summary>
    Primitive,

    /// <summary>A string that may not be null.</summary>
    String,

    /// <summary>A string that may be null.</summary>
    NullableString,

    /// <summary>An enum, written as its underlying integer.</summary>
    Enum,

    /// <summary>A <c>Nullable&lt;T&gt;</c>: a presence flag, then the value.</summary>
    NullableValue,

    /// <summary>A reference annotated as nullable: a presence flag, then the value.</summary>
    NullableReference,

    /// <summary>An array or an <c>IReadOnlyList&lt;T&gt;</c>: a count, then the items.</summary>
    List,

    /// <summary>A type rebuilt from a public constructor whose parameters match its properties, decomposed recursively.</summary>
    Composite,

    /// <summary>Another bus message, written by its own generated serializer.</summary>
    Message,

    /// <summary>A type written by a registered <c>IBusConverter&lt;T&gt;</c>.</summary>
    Converter,
}
