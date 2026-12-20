namespace Njord.Serialization;

/// <summary>
/// A message sent on the bus. Implemented by the generated serializer of every type marked with
/// <see cref="BusMessageAttribute"/>; never implemented by hand.
/// </summary>
/// <typeparam name="TSelf">The message type itself.</typeparam>
public interface IBusMessage<TSelf>
    where TSelf : IBusMessage<TSelf>
{
    /// <summary>Identifier of the message type on the wire.</summary>
    static abstract MessageTypeId MessageType { get; }

    /// <summary>Exact number of bytes <see cref="Write"/> produces for this message.</summary>
    int GetSerializedSize();

    /// <summary>Writes the message, member by member in the order of its constructor parameters.</summary>
    void Write(ref BusWriter writer);

    /// <summary>Reads a message written by <see cref="Write"/>.</summary>
    /// <exception cref="InvalidDataException">The bytes are truncated or malformed.</exception>
    static abstract TSelf Read(ref BusReader reader);
}
