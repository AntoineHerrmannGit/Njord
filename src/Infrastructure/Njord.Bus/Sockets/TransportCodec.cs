using System.Buffers;
using System.Buffers.Binary;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Serialization;

namespace Njord.Bus.Sockets;

/// <summary>
/// Writes the messages of a bus socket, and cuts them back out of the byte stream (docs/04-protocole-bus.md §9).
/// Each message: its length on four bytes (what follows), its opcode on one byte, then its fields.
/// </summary>
public static class TransportCodec
{
    /// <summary>Largest message accepted, length prefix excluded: a larger length means a corrupted stream.</summary>
    public const int MaximumMessageSize = 16 * 1024 * 1024;

    /// <summary>Version of this socket protocol, checked by the handshake: messages, layouts and opcodes.</summary>
    public const ushort ProtocolVersion = 2;

    private const int LengthSize = BusSize.FourBytes;
    private const int OpcodeSize = BusSize.OneByte;

    /// <summary>Exact number of bytes <see cref="Write"/> produces for <paramref name="message"/>, length prefix included.</summary>
    public static int GetSize(in TransportMessage message)
        => LengthSize + OpcodeSize + GetBodySize(message);

    /// <summary>Writes <paramref name="message"/> at the start of <paramref name="destination"/>; returns the bytes written.</summary>
    /// <exception cref="InvalidOperationException">The message is larger than <see cref="MaximumMessageSize"/>, or
    /// <paramref name="destination"/> is smaller than <see cref="GetSize"/>.</exception>
    public static int Write(Span<byte> destination, in TransportMessage message)
    {
        var bodySize = GetBodySize(message);
        var length = OpcodeSize + bodySize;
        if (length > MaximumMessageSize)
        {
            throw new InvalidOperationException($"A bus message of {length} bytes exceeds the maximum of {MaximumMessageSize} bytes.");
        }

        var writer = new BusWriter(destination);
        writer.WriteUInt32((uint)length);
        writer.WriteByte((byte)message.Opcode);
        switch (message.Opcode)
        {
            case TransportOpcode.Publish:
                break;
            case TransportOpcode.Deliver:
            case TransportOpcode.Unsubscribe:
                writer.WriteInt64(message.SubscriptionId);
                break;
            case TransportOpcode.Subscribe:
                var route = message.Route!;
                writer.WriteInt64(route.Id);
                writer.WriteByte((byte)route.Kind);
                writer.WriteUInt16(route.MessageType.Value);
                writer.WriteString(route.Pattern.ToString());
                break;
            case TransportOpcode.Flush:
            case TransportOpcode.Flushed:
                writer.WriteInt64(message.FlushId);
                break;
            case TransportOpcode.Hello:
                var catalogs = message.Catalogs!.Catalogs;
                writer.WriteUInt16(message.ProtocolVersion);
                writer.WriteUInt32(ToMilliseconds(message.DeadAfter));
                writer.WriteCount(catalogs.Count);
                foreach (var catalog in catalogs)
                {
                    writer.WriteString(catalog.Name);
                    writer.WriteUInt64(catalog.Fingerprint);
                }

                break;
            case TransportOpcode.Welcome:
                writer.WriteUInt32(ToMilliseconds(message.DeadAfter));
                break;
            case TransportOpcode.Rejected:
                writer.WriteString(message.Reason!);
                break;
            case TransportOpcode.Heartbeat:
                break;
            default:
                throw new InvalidOperationException($"Unknown opcode {message.Opcode}.");
        }

        var written = writer.Written;
        var frame = message.Frame;
        if (frame != null)
        {
            written += BusFrameCodec.Write(destination[written..], frame);
        }

        return written;
    }

    /// <summary>
    /// Cuts the first complete message out of <paramref name="buffer"/> and moves <paramref name="buffer"/> past it;
    /// false when the message is not complete yet. The message owns its bytes: they outlive the buffer.
    /// </summary>
    /// <exception cref="InvalidDataException">The stream is corrupted: impossible length, unknown opcode, malformed fields.</exception>
    public static bool TryRead(ref ReadOnlySequence<byte> buffer, out TransportMessage message)
    {
        message = default;
        if (buffer.Length < LengthSize)
        {
            return false;
        }

        Span<byte> lengthBytes = stackalloc byte[LengthSize];
        buffer.Slice(0, LengthSize).CopyTo(lengthBytes);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(lengthBytes);
        if (length < OpcodeSize || length > MaximumMessageSize)
        {
            throw new InvalidDataException($"Invalid bus message length {length}.");
        }

        if (buffer.Length < LengthSize + length)
        {
            return false;
        }

        var bytes = buffer.Slice(LengthSize, length).ToArray();
        buffer = buffer.Slice(LengthSize + length);
        message = Decode(bytes);
        return true;
    }

    private static int GetBodySize(in TransportMessage message)
    {
        switch (message.Opcode)
        {
            case TransportOpcode.Publish:
                return BusFrameCodec.GetSize(message.Frame!);
            case TransportOpcode.Deliver:
                return BusSize.EightBytes + BusFrameCodec.GetSize(message.Frame!);
            case TransportOpcode.Subscribe:
                var pattern = message.Route!.Pattern.ToString();
                return BusSize.EightBytes + BusSize.OneByte + BusSize.TwoBytes + BusSize.OfString(pattern);
            case TransportOpcode.Unsubscribe:
            case TransportOpcode.Flush:
            case TransportOpcode.Flushed:
                return BusSize.EightBytes;
            case TransportOpcode.Hello:
                var size = BusSize.TwoBytes + BusSize.FourBytes + BusSize.Count;
                foreach (var catalog in message.Catalogs!.Catalogs)
                {
                    size += BusSize.OfString(catalog.Name) + BusSize.EightBytes;
                }

                return size;
            case TransportOpcode.Welcome:
                return BusSize.FourBytes;
            case TransportOpcode.Rejected:
                return BusSize.OfString(message.Reason!);
            case TransportOpcode.Heartbeat:
                return 0;
            default:
                throw new InvalidOperationException($"Unknown opcode {message.Opcode}.");
        }
    }

    private static TransportMessage Decode(byte[] bytes)
    {
        var opcode = (TransportOpcode)bytes[0];
        var body = bytes.AsMemory(OpcodeSize);
        var reader = new BusReader(body.Span);
        switch (opcode)
        {
            case TransportOpcode.Publish:
                return TransportMessage.Publish(BusFrameCodec.Read(body));
            case TransportOpcode.Deliver:
                var subscriptionId = reader.ReadInt64();
                return TransportMessage.Deliver(subscriptionId, BusFrameCodec.Read(body[BusSize.EightBytes..]));
            case TransportOpcode.Subscribe:
                return TransportMessage.Subscribe(ReadRoute(ref reader));
            case TransportOpcode.Unsubscribe:
                return TransportMessage.Unsubscribe(ReadLastInt64(ref reader));
            case TransportOpcode.Flush:
                return TransportMessage.Flush(ReadLastInt64(ref reader));
            case TransportOpcode.Flushed:
                return TransportMessage.Flushed(ReadLastInt64(ref reader));
            case TransportOpcode.Hello:
                return ReadHello(ref reader);
            case TransportOpcode.Welcome:
                var routerDeadAfter = ReadDeadAfter(ref reader);
                EnsureFullyRead(ref reader);
                return TransportMessage.Welcome(routerDeadAfter);
            case TransportOpcode.Rejected:
                var reason = reader.ReadString();
                EnsureFullyRead(ref reader);
                return TransportMessage.Rejected(reason);
            case TransportOpcode.Heartbeat:
                EnsureFullyRead(ref reader);
                return TransportMessage.Heartbeat();
            default:
                throw new InvalidDataException($"Unknown bus message opcode {(byte)opcode}.");
        }
    }

    private static SubscriptionRoute ReadRoute(ref BusReader reader)
    {
        var id = reader.ReadInt64();
        var kind = (MessageKind)reader.ReadByte();
        var messageType = new MessageTypeId(reader.ReadUInt16());
        var pattern = reader.ReadString();
        EnsureFullyRead(ref reader);
        if (!Enum.IsDefined(kind))
        {
            throw new InvalidDataException($"Invalid message kind {(byte)kind} in a subscription.");
        }

        try
        {
            return new SubscriptionRoute(id, new TopicPattern(pattern), kind, messageType);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid subscription pattern: {exception.Message}", exception);
        }
    }

    private static TransportMessage ReadHello(ref BusReader reader)
    {
        // The version comes first and decides the layout of the rest: a hello of another version is refused by the
        // router, which needs only its version to say why.
        var protocolVersion = reader.ReadUInt16();
        if (protocolVersion != ProtocolVersion)
        {
            return TransportMessage.HelloOfOtherVersion(protocolVersion);
        }

        var clientDeadAfter = ReadDeadAfter(ref reader);
        var count = reader.ReadCount(BusSize.OfString(string.Empty) + BusSize.EightBytes);
        var catalogs = new List<BusCatalogIdentity>(count);
        for (var index = 0; index < count; index++)
        {
            var name = reader.ReadString();
            catalogs.Add(new BusCatalogIdentity(name, reader.ReadUInt64()));
        }

        EnsureFullyRead(ref reader);
        try
        {
            return TransportMessage.Hello(protocolVersion, clientDeadAfter, BusCatalogSet.AsDeclared(catalogs));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid hello: {exception.Message}", exception);
        }
    }

    private static uint ToMilliseconds(TimeSpan delay)
        => (uint)delay.TotalMilliseconds;

    private static TimeSpan ReadDeadAfter(ref BusReader reader)
    {
        var milliseconds = reader.ReadUInt32();
        if (milliseconds == 0)
        {
            throw new InvalidDataException("A connection cannot ask to be considered dead after no silence at all.");
        }

        return TimeSpan.FromMilliseconds(milliseconds);
    }

    private static long ReadLastInt64(ref BusReader reader)
    {
        var value = reader.ReadInt64();
        EnsureFullyRead(ref reader);
        return value;
    }

    private static void EnsureFullyRead(ref BusReader reader)
    {
        if (reader.Remaining != 0)
        {
            throw new InvalidDataException($"{reader.Remaining} unexpected bytes at the end of a bus message.");
        }
    }
}
