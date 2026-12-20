using Njord.Bus.Frames;

namespace Njord.Bus.Delivery;

/// <summary>
/// Where a subscription stands on the events of one producer on one topic: the last sequence number handed to its
/// handler, and the events held back until the missing ones before them arrive.
/// </summary>
internal sealed class SourceProgress
{
    /// <summary>False until the first event is handed over, or after a gap of unknown end: the next event starts afresh.</summary>
    public bool HasStarted { get; private set; }

    /// <summary>The sequence number of the last event handed to the handler, or skipped as missing.</summary>
    public long LastDelivered { get; private set; }

    /// <summary>True while the router is asked again for the missing events of this source alone.</summary>
    public bool IsReplaying { get; set; }

    /// <summary>The events received after missing ones, by sequence number.</summary>
    public SortedDictionary<long, BusFrame> Held { get; } = [];

    /// <summary>The lowest sequence number held; zero when none is.</summary>
    public long FirstHeld
        => Held.Count == 0 ? 0 : Held.Keys.First();

    /// <summary>Starts, or starts again, right before <paramref name="sequence"/>.</summary>
    public void StartBefore(long sequence)
    {
        HasStarted = true;
        LastDelivered = sequence - 1;
    }

    /// <summary>Handed over, or given up as missing, up to <paramref name="sequence"/>.</summary>
    public void AdvanceTo(long sequence)
        => LastDelivered = Math.Max(LastDelivered, sequence);

    /// <summary>A gap of unknown end: the next event, held or received, starts afresh.</summary>
    public void Restart()
        => HasStarted = false;

    public void Hold(BusFrame frame)
        => Held.TryAdd(frame.Envelope.Sequence, frame);
}
