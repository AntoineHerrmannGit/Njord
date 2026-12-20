namespace Njord.Serialization;

/// <summary>
/// Marks a partial type as a bus message: its serializer and its <see cref="IBusMessage{TSelf}"/> implementation are
/// generated at build time. Any member type is accepted if it is a primitive, a string, an enum, a nullable, a list,
/// another message, a type with a registered <see cref="IBusConverter{T}"/>, or a type rebuilt from a public
/// constructor whose parameters match its public properties (decomposed recursively).
/// </summary>
/// <param name="typeId">Identifier of the message type on the wire, unique in the assembly and greater than zero.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class BusMessageAttribute(ushort typeId) : Attribute
{
    /// <summary>Identifier of the message type on the wire.</summary>
    public ushort Identifier { get; } = typeId;
}
