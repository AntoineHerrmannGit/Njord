using Njord.Domain.Time;

namespace Njord.Bus.Routing;

/// <summary>
/// What the router knows of the events of one producer on one topic: those it still keeps, in order, and the bounds of
/// what it recorded and evicted, so that it can tell a client which events are gone for good. Kept as long as the
/// router runs, even once all its events are evicted.
/// </summary>
internal sealed class ReplayHistory
{
    public ReplayHistory(ProducerTopic source, long firstSequence)
    {
        Source = source;
        FirstSequence = firstSequence;
    }

    public ProducerTopic Source { get; }

    /// <summary>The first sequence number the router recorded: earlier ones went to a previous router, if any.</summary>
    public long FirstSequence { get; }

    /// <summary>The events still kept, oldest first.</summary>
    public Queue<ReplayEntry> Entries { get; } = new();

    /// <summary>The sequence number of the last event evicted; zero if none.</summary>
    public long LastEvictedSequence { get; private set; }

    /// <summary>When the last event evicted had been recorded.</summary>
    public Timestamp LastEvictedRecordedAt { get; private set; }

    /// <summary>Forgets its oldest event, which <paramref name="entry"/> must be.</summary>
    public void EvictOldest(ReplayEntry entry)
    {
        Entries.Dequeue();
        LastEvictedSequence = entry.Sequence;
        LastEvictedRecordedAt = entry.RecordedAt;
    }
}
