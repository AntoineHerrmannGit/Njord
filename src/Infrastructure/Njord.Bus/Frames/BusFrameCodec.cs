using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Frames;

/// <summary>
/// Writes a frame as bytes, and back, for the transports that leave the process (docs/04-protocole-bus.md §7).
/// Layout: message type, kind, sent at, topic, the fields of the kind, then the payload up to the end.
/// </summary>
public static class BusFrameCodec
{
    private const int CommonSize = BusSize.TwoBytes + BusSize.OneByte + BusSize.EightBytes;

    /// <summary>Exact number of bytes <see cref="Write"/> produces for <paramref name="frame"/>.</summary>
    public static int GetSize(BusFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var envelope = frame.Envelope;
        var size = CommonSize + BusSize.OfString(envelope.Topic.ToString()) + frame.Payload.Length;
        switch (envelope.Kind)
        {
            case MessageKind.Event:
                return size + BusSize.EightBytes + BusSize.SixteenBytes;
            case MessageKind.Command:
            case MessageKind.Request:
                return size + BusSize.SixteenBytes + BusSize.OfString(envelope.ReplyTo.ToString());
            default:
                return size + BusSize.SixteenBytes;
        }
    }

    /// <summary>Writes <paramref name="frame"/> at the start of <paramref name="destination"/>; returns the bytes written.</summary>
    /// <exception cref="InvalidOperationException"><paramref name="destination"/> is smaller than <see cref="GetSize"/>.</exception>
    public static int Write(Span<byte> destination, BusFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var envelope = frame.Envelope;
        var writer = new BusWriter(destination);
        writer.WriteUInt16(envelope.MessageType.Value);
        writer.WriteByte((byte)envelope.Kind);
        writer.WriteInt64(envelope.SentAt.Nanoseconds);
        writer.WriteString(envelope.Topic.ToString());
        switch (envelope.Kind)
        {
            case MessageKind.Event:
                writer.WriteInt64(envelope.Sequence);
                writer.WriteGuid(envelope.Producer);
                break;
            case MessageKind.Command:
            case MessageKind.Request:
                writer.WriteGuid(envelope.MessageId);
                writer.WriteString(envelope.ReplyTo.ToString());
                break;
            default:
                writer.WriteGuid(envelope.CorrelationId);
                break;
        }

        var written = writer.Written;
        frame.Payload.Span.CopyTo(destination[written..]);
        return written + frame.Payload.Length;
    }

    /// <summary>Reads a frame; its payload is a slice of <paramref name="bytes"/>, not a copy.</summary>
    /// <exception cref="InvalidDataException">The bytes are truncated or malformed.</exception>
    public static BusFrame Read(ReadOnlyMemory<byte> bytes)
    {
        var reader = new BusReader(bytes.Span);
        var messageType = new MessageTypeId(reader.ReadUInt16());
        var kind = (MessageKind)reader.ReadByte();
        var sentAt = new Timestamp(reader.ReadInt64());
        var topic = ReadTopic(ref reader);
        try
        {
            var envelope = ReadEnvelope(ref reader, messageType, kind, topic, sentAt);
            var headerSize = bytes.Length - reader.Remaining;
            return new BusFrame(envelope, bytes[headerSize..]);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid envelope: {exception.Message}", exception);
        }
    }

    private static BusEnvelope ReadEnvelope(ref BusReader reader, MessageTypeId messageType, MessageKind kind, BusTopic topic, Timestamp sentAt)
    {
        switch (kind)
        {
            case MessageKind.Event:
                var sequence = reader.ReadInt64();
                return BusEnvelope.Event(messageType, topic, reader.ReadGuid(), sequence, sentAt);
            case MessageKind.Command:
                return BusEnvelope.Command(messageType, topic, reader.ReadGuid(), ReadTopic(ref reader), sentAt);
            case MessageKind.Request:
                return BusEnvelope.Request(messageType, topic, reader.ReadGuid(), ReadTopic(ref reader), sentAt);
            case MessageKind.Reply:
                return BusEnvelope.Reply(messageType, topic, reader.ReadGuid(), sentAt);
            default:
                throw new InvalidDataException($"Invalid message kind {(byte)kind}.");
        }
    }

    private static BusTopic ReadTopic(ref BusReader reader)
    {
        var text = reader.ReadString();
        if (!BusTopic.TryCreate(text, out var topic))
        {
            throw new InvalidDataException($"Invalid topic '{text}'.");
        }

        return topic;
    }
}
