using System.Buffers.Binary;
using System.Text;

namespace Njord.Serialization;

/// <summary>
/// Reads bus values written by <see cref="BusWriter"/>. Truncated or malformed bytes raise
/// <see cref="InvalidDataException"/>: the connection that sent them is then closed by the bus.
/// </summary>
public ref struct BusReader
{
    private readonly ReadOnlySpan<byte> _buffer;
    private int _position;

    /// <summary>Creates a reader at the start of <paramref name="buffer"/>.</summary>
    public BusReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    /// <summary>Number of bytes not read yet.</summary>
    public readonly int Remaining
        => _buffer.Length - _position;

    #region Primitive values

    /// <summary>Reads a boolean written as one byte, 0 or 1.</summary>
    public bool ReadBoolean()
    {
        var value = ReadByte();
        if (value > 1)
        {
            throw new InvalidDataException($"Invalid boolean byte {value} at position {_position - 1}.");
        }

        return value == 1;
    }

    /// <summary>Reads a byte.</summary>
    public byte ReadByte()
        => Take(BusSize.OneByte)[0];

    /// <summary>Reads a signed 16-bit integer.</summary>
    public short ReadInt16()
        => BinaryPrimitives.ReadInt16LittleEndian(Take(BusSize.TwoBytes));

    /// <summary>Reads an unsigned 16-bit integer.</summary>
    public ushort ReadUInt16()
        => BinaryPrimitives.ReadUInt16LittleEndian(Take(BusSize.TwoBytes));

    /// <summary>Reads a signed 32-bit integer.</summary>
    public int ReadInt32()
        => BinaryPrimitives.ReadInt32LittleEndian(Take(BusSize.FourBytes));

    /// <summary>Reads an unsigned 32-bit integer.</summary>
    public uint ReadUInt32()
        => BinaryPrimitives.ReadUInt32LittleEndian(Take(BusSize.FourBytes));

    /// <summary>Reads a signed 64-bit integer.</summary>
    public long ReadInt64()
        => BinaryPrimitives.ReadInt64LittleEndian(Take(BusSize.EightBytes));

    /// <summary>Reads an unsigned 64-bit integer.</summary>
    public ulong ReadUInt64()
        => BinaryPrimitives.ReadUInt64LittleEndian(Take(BusSize.EightBytes));

    /// <summary>Reads a 64-bit floating-point number.</summary>
    public double ReadDouble()
        => BinaryPrimitives.ReadDoubleLittleEndian(Take(BusSize.EightBytes));

    /// <summary>Reads a decimal written as its four 32-bit parts.</summary>
    public decimal ReadDecimal()
    {
        Span<int> parts = stackalloc int[4];
        for (var index = 0; index < parts.Length; index++)
        {
            parts[index] = ReadInt32();
        }

        try
        {
            return new decimal(parts);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("Invalid decimal parts.", exception);
        }
    }

    /// <summary>Reads a GUID.</summary>
    public Guid ReadGuid()
        => new(Take(BusSize.SixteenBytes));

    /// <summary>Reads a string that may not be null.</summary>
    public string ReadString()
    {
        var length = ReadInt32();
        if (length < 0)
        {
            throw new InvalidDataException($"Invalid string length {length} at position {_position - BusSize.FourBytes}.");
        }

        return Encoding.UTF8.GetString(Take(length));
    }

    /// <summary>Reads a string that may be null (length -1).</summary>
    public string? ReadNullableString()
    {
        var length = ReadInt32();
        if (length == -1)
        {
            return null;
        }

        if (length < 0)
        {
            throw new InvalidDataException($"Invalid string length {length} at position {_position - BusSize.FourBytes}.");
        }

        return Encoding.UTF8.GetString(Take(length));
    }

    /// <summary>
    /// Reads the number of items of a list. The count is checked against the remaining bytes, so a corrupted count
    /// cannot allocate a huge array.
    /// </summary>
    /// <param name="minimumItemSize">Smallest size of one item, in bytes; at least 1.</param>
    public int ReadCount(int minimumItemSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumItemSize, 1);
        var count = ReadInt32();
        var minimumSize = (long)count * minimumItemSize;
        if (count < 0 || minimumSize > Remaining)
        {
            throw new InvalidDataException($"Invalid item count {count} with {Remaining} bytes remaining.");
        }

        return count;
    }

    #endregion

    #region Wide and temporal values

    /// <summary>Reads a signed 8-bit integer.</summary>
    public sbyte ReadSByte()
        => unchecked((sbyte)ReadByte());

    /// <summary>Reads a character written as its UTF-16 code unit.</summary>
    public char ReadChar()
        => (char)ReadUInt16();

    /// <summary>Reads a 32-bit floating-point number.</summary>
    public float ReadSingle()
        => BinaryPrimitives.ReadSingleLittleEndian(Take(BusSize.FourBytes));

    /// <summary>Reads a signed 128-bit integer.</summary>
    public Int128 ReadInt128()
        => BinaryPrimitives.ReadInt128LittleEndian(Take(BusSize.SixteenBytes));

    /// <summary>Reads an unsigned 128-bit integer.</summary>
    public UInt128 ReadUInt128()
        => BinaryPrimitives.ReadUInt128LittleEndian(Take(BusSize.SixteenBytes));

    /// <summary>Reads a date written as its day number.</summary>
    public DateOnly ReadDate()
    {
        var dayNumber = ReadInt32();
        var maximum = DateOnly.MaxValue.DayNumber;
        if (dayNumber < 0 || dayNumber > maximum)
        {
            throw new InvalidDataException($"Invalid day number {dayNumber}.");
        }

        return DateOnly.FromDayNumber(dayNumber);
    }

    /// <summary>Reads a time of day written as its ticks.</summary>
    public TimeOnly ReadTime()
    {
        var ticks = ReadInt64();
        if (ticks < 0 || ticks > TimeOnly.MaxValue.Ticks)
        {
            throw new InvalidDataException($"Invalid time of day ticks {ticks}.");
        }

        return new TimeOnly(ticks);
    }

    /// <summary>Reads a duration written as its ticks.</summary>
    public TimeSpan ReadTimeSpan()
        => new(ReadInt64());

    #endregion

    private ReadOnlySpan<byte> Take(int size)
    {
        if (size > Remaining)
        {
            throw new InvalidDataException($"Truncated data: {size} bytes needed at position {_position}, {Remaining} remaining.");
        }

        var slot = _buffer.Slice(_position, size);
        _position += size;
        return slot;
    }
}
