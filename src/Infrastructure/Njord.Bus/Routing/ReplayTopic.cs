using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Domain.Time;

namespace Njord.Bus.Routing;

/// <summary>
/// The events kept for replay on one topic, oldest first: their frames written one after the other in a ring of bytes,
/// and their entries in a ring of their own. Every eviction takes the oldest event of a topic, so each topic is a
/// queue. The garbage collector sees two arrays per topic, whatever the number of events: none of them is an object.
/// </summary>
internal sealed class ReplayTopic
{
    private const int InitialStorage = 4 * 1024;
    private const int InitialEntries = 16;

    private byte[] _storage = new byte[InitialStorage];
    private ReplayEntry[] _entries = new ReplayEntry[InitialEntries];
    private int _first;
    private int _head;
    private int _tail;
    private int _storedBytes;

    public ReplayTopic(BusTopic topic)
    {
        Topic = topic;
    }

    public BusTopic Topic { get; }

    public int Count { get; private set; }

    /// <summary>The oldest event kept; <see cref="Count"/> must be positive.</summary>
    public ReplayEntry Oldest
        => _entries[_first];

    /// <summary>The event kept at <paramref name="index"/>, from the oldest.</summary>
    public ReplayEntry At(int index)
        => _entries[(_first + index) % _entries.Length];

    #region Recording

    /// <summary>Writes the frame of an event after the others.</summary>
    public void Append(BusFrame frame, long position, Timestamp recordedAt, int size)
    {
        var offset = Reserve(size);
        BusFrameCodec.Write(_storage.AsSpan(offset, size), frame);
        _tail = offset + size;
        _storedBytes += size;
        if (Count == _entries.Length)
        {
            ResizeEntries(_entries.Length * 2);
        }

        var envelope = frame.Envelope;
        _entries[(_first + Count) % _entries.Length] = new ReplayEntry(
            position, envelope.Sequence, envelope.Producer, envelope.MessageType, recordedAt, offset, size);
        Count++;
    }

    /// <summary>A copy of the frame of <paramref name="entry"/>, which outlives the storage being written over.</summary>
    public byte[] CopyOf(in ReplayEntry entry)
        => _storage.AsSpan(entry.Offset, entry.Size).ToArray();

    /// <summary>
    /// Where a frame of <paramref name="size"/> bytes goes: after the newest, or at the start of the ring if the end
    /// is too short and the start is free; otherwise the storage grows.
    /// </summary>
    private int Reserve(int size)
    {
        if (Count == 0)
        {
            _head = 0;
            _tail = 0;
            if (_storage.Length < size)
            {
                _storage = new byte[Math.Max(_storage.Length * 2, size)];
            }

            return 0;
        }

        var isWrapped = _tail <= _head;
        if (isWrapped && _head - _tail >= size)
        {
            return _tail;
        }

        if (!isWrapped && _storage.Length - _tail >= size)
        {
            return _tail;
        }

        if (!isWrapped && _head >= size)
        {
            return 0;
        }

        Compact(Math.Max(_storage.Length * 2, _storedBytes + size));
        return _tail;
    }

    #endregion

    #region Eviction

    /// <summary>Removes the oldest event; <see cref="Count"/> must be positive.</summary>
    public ReplayEntry RemoveOldest()
    {
        var oldest = _entries[_first];
        _entries[_first] = default;
        _first = (_first + 1) % _entries.Length;
        Count--;
        _storedBytes -= oldest.Size;
        if (Count > 0)
        {
            _head = _entries[_first].Offset;
        }

        var isMostlyEmpty = _storage.Length > InitialStorage && _storedBytes < _storage.Length / 4;
        if (isMostlyEmpty)
        {
            Compact(_storage.Length / 2);
        }

        return oldest;
    }

    #endregion

    #region Layout

    /// <summary>Moves the frames, oldest first, to the start of a storage of <paramref name="capacity"/> bytes.</summary>
    private void Compact(int capacity)
    {
        var storage = new byte[capacity];
        var offset = 0;
        for (var index = 0; index < Count; index++)
        {
            var slot = (_first + index) % _entries.Length;
            var entry = _entries[slot];
            _storage.AsSpan(entry.Offset, entry.Size).CopyTo(storage.AsSpan(offset));
            _entries[slot] = entry with { Offset = offset };
            offset += entry.Size;
        }

        _storage = storage;
        _head = 0;
        _tail = offset;
    }

    private void ResizeEntries(int capacity)
    {
        var entries = new ReplayEntry[capacity];
        for (var index = 0; index < Count; index++)
        {
            entries[index] = _entries[(_first + index) % _entries.Length];
        }

        _entries = entries;
        _first = 0;
    }

    #endregion
}
