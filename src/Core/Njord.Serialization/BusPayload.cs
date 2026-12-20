namespace Njord.Serialization;

/// <summary>Serializes a whole message into a payload, and back. The payload holds the message only, no type identifier.</summary>
public static class BusPayload
{
    /// <summary>Exact size of the payload of <paramref name="message"/>.</summary>
    public static int GetSize<TMessage>(in TMessage message)
        where TMessage : IBusMessage<TMessage>
        => message.GetSerializedSize();

    /// <summary>Writes <paramref name="message"/> at the start of <paramref name="destination"/>; returns the bytes written.</summary>
    /// <exception cref="InvalidOperationException"><paramref name="destination"/> is smaller than <see cref="GetSize{TMessage}"/>.</exception>
    public static int Write<TMessage>(Span<byte> destination, in TMessage message)
        where TMessage : IBusMessage<TMessage>
    {
        var writer = new BusWriter(destination);
        message.Write(ref writer);
        return writer.Written;
    }

    /// <summary>Reads a message from a payload that holds exactly one message.</summary>
    /// <exception cref="InvalidDataException">The payload is truncated, malformed or longer than the message.</exception>
    public static TMessage Read<TMessage>(ReadOnlySpan<byte> payload)
        where TMessage : IBusMessage<TMessage>
    {
        var reader = new BusReader(payload);
        var message = TMessage.Read(ref reader);
        if (reader.Remaining != 0)
        {
            throw new InvalidDataException($"{reader.Remaining} unread bytes after a {typeof(TMessage).Name} message.");
        }

        return message;
    }
}
