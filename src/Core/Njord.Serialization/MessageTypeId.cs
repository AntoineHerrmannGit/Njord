namespace Njord.Serialization;

/// <summary>Identifier of a message type on the wire, declared by <see cref="BusMessageAttribute"/>.</summary>
/// <param name="Value">Positive identifier; zero means <see cref="None"/>.</param>
public readonly record struct MessageTypeId(ushort Value)
{
    /// <summary>No message type: the default value.</summary>
    public static MessageTypeId None
        => default;

    /// <summary>The identifier prefixed with <c>#</c>, e.g. <c>#101</c>.</summary>
    public override string ToString()
        => $"#{Value}";
}
