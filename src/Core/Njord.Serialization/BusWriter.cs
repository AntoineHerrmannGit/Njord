using System.Buffers.Binary;
using System.Text;

namespace Njord.Serialization;

/// <summary>
/// Writes bus values into a buffer sized beforehand with <see cref="IBusMessage{TSelf}.GetSerializedSize"/>.
/// Little-endian, fixed width, no allocation (docs/04-protocole-bus.md).
/// </summary>
public ref struct BusWriter
{
    private readonly Span<byte> _buffer;
    private int _position;

    /// <summary>Creates a writer at the start of <paramref name="buffer"/>.</summary>
    public BusWriter(Span<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    /// <summary>Number of bytes written so far.</summary>
    public readonly int Written
        => _position;

    #region Primitive values

    /// <summary>Writes a boolean as one byte, 0 or 1.</summary>
    public void WriteBoolean(bool value)
        => WriteByte(value ? (byte)1 : (byte)0);

    /// <summary>Writes a byte.</summary>
    public void WriteByte(byte value)
        => Reserve(BusSize.OneByte)[0] = value;

    /// <summary>Writes a signed 16-bit integer.</summary>
    public void WriteInt16(short value)
        => BinaryPrimitives.WriteInt16LittleEndian(Reserve(BusSize.TwoBytes), value);

    /// <summary>Writes an unsigned 16-bit integer.</summary>
    public void WriteUInt16(ushort value)
        => BinaryPrimitives.WriteUInt16LittleEndian(Reserve(BusSize.TwoBytes), value);

    /// <summary>Writes a signed 32-bit integer.</summary>
    public void WriteInt32(int value)
        => BinaryPrimitives.WriteInt32LittleEndian(Reserve(BusSize.FourBytes), value);

    /// <summary>Writes an unsigned 32-bit integer.</summary>
    public void WriteUInt32(uint value)
        => BinaryPrimitives.WriteUInt32LittleEndian(Reserve(BusSize.FourBytes), value);

    /// <summary>Writes a signed 64-bit integer.</summary>
    public void WriteInt64(long value)
        => BinaryPrimitives.WriteInt64LittleEndian(Reserve(BusSize.EightBytes), value);

    /// <summary>Writes an unsigned 64-bit integer.</summary>
    public void WriteUInt64(ulong value)
        => BinaryPrimitives.WriteUInt64LittleEndian(Reserve(BusSize.EightBytes), value);

    /// <summary>Writes a 64-bit floating-point number.</summary>
    public void WriteDouble(double value)
        => BinaryPrimitives.WriteDoubleLittleEndian(Reserve(BusSize.EightBytes), value);

    /// <summary>Writes a decimal as its four 32-bit parts (low, middle, high, flags).</summary>
    public void WriteDecimal(decimal value)
    {
        Span<int> parts = stackalloc int[4];
        decimal.GetBits(value, parts);
        foreach (var part in parts)
        {
            WriteInt32(part);
        }
    }

    /// <summary>Writes a GUID in its 16-byte little-endian layout.</summary>
    public void WriteGuid(Guid value)
        => value.TryWriteBytes(Reserve(BusSize.SixteenBytes));

    /// <summary>Writes a string: UTF-8 length as a 32-bit integer, then UTF-8 bytes.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    public void WriteString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var length = Encoding.UTF8.GetByteCount(value);
        WriteInt32(length);
        Encoding.UTF8.GetBytes(value, Reserve(length));
    }

    /// <summary>Writes a string that may be null; null is written as the length -1.</summary>
    public void WriteNullableString(string? value)
    {
        if (value is null)
        {
            WriteInt32(-1);
            return;
        }

        WriteString(value);
    }

    /// <summary>Writes the number of items of a list that follows.</summary>
    public void WriteCount(int count)
        => WriteInt32(count);

    #endregion

    #region Wide and temporal values

    /// <summary>Writes a signed 8-bit integer.</summary>
    public void WriteSByte(sbyte value)
        => WriteByte(unchecked((byte)value));

    /// <summary>Writes a character as its UTF-16 code unit.</summary>
    public void WriteChar(char value)
        => WriteUInt16(value);

    /// <summary>Writes a 32-bit floating-point number.</summary>
    public void WriteSingle(float value)
        => BinaryPrimitives.WriteSingleLittleEndian(Reserve(BusSize.FourBytes), value);

    /// <summary>Writes a signed 128-bit integer.</summary>
    public void WriteInt128(Int128 value)
        => BinaryPrimitives.WriteInt128LittleEndian(Reserve(BusSize.SixteenBytes), value);

    /// <summary>Writes an unsigned 128-bit integer.</summary>
    public void WriteUInt128(UInt128 value)
        => BinaryPrimitives.WriteUInt128LittleEndian(Reserve(BusSize.SixteenBytes), value);

    /// <summary>Writes a date as its day number.</summary>
    public void WriteDate(DateOnly value)
        => WriteInt32(value.DayNumber);

    /// <summary>Writes a time of day as its ticks.</summary>
    public void WriteTime(TimeOnly value)
        => WriteInt64(value.Ticks);

    /// <summary>Writes a duration as its ticks.</summary>
    public void WriteTimeSpan(TimeSpan value)
        => WriteInt64(value.Ticks);

    #endregion

    private Span<byte> Reserve(int size)
    {
        if (size > _buffer.Length - _position)
        {
            throw new InvalidOperationException(
                $"The buffer is too small: {size} more bytes needed at position {_position} of {_buffer.Length}.");
        }

        var slot = _buffer.Slice(_position, size);
        _position += size;
        return slot;
    }
}
