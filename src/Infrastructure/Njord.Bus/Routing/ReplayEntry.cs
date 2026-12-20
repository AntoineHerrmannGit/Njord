using Njord.Bus.Frames;
using Njord.Domain.Time;

namespace Njord.Bus.Routing;

/// <summary>An event kept by the replay buffer, until evicted: its frame is then released.</summary>
internal sealed class ReplayEntry
{
    public ReplayEntry(BusFrame frame, long position, Timestamp recordedAt, int size)
    {
        Frame = frame;
        Sequence = frame.Envelope.Sequence;
        Position = position;
        RecordedAt = recordedAt;
        Size = size;
    }

    /// <summary>The event; null once evicted.</summary>
    public BusFrame? Frame { get; private set; }

    /// <summary>Its rank among all the events recorded by the router.</summary>
    public long Position { get; }

    /// <summary>When the router recorded it.</summary>
    public Timestamp RecordedAt { get; }

    /// <summary>Bytes it counts for, against the bound of the buffer.</summary>
    public int Size { get; }

    /// <summary>Its sequence number, kept once evicted.</summary>
    public long Sequence { get; }

    public bool IsEvicted
        => Frame == null;

    public void Evict()
        => Frame = null;
}
