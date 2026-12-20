using Njord.Domain.Time;

namespace Njord.Bus.Routing;

/// <summary>
/// What the router remembers of one source, for as long as it runs: the first sequence number it received, and the
/// last one evicted, so that it can tell what is gone for good. The events themselves lie in their topic.
/// </summary>
internal sealed class ReplayHistory
{
    public ReplayHistory(ProducerTopic source, long firstSequence)
    {
        Source = source;
        FirstSequence = firstSequence;
    }

    public ProducerTopic Source { get; }

    public long FirstSequence { get; }

    public long LastEvictedSequence { get; private set; }

    public Timestamp LastEvictedRecordedAt { get; private set; }

    /// <summary>The oldest event of the source kept so far was evicted.</summary>
    public void Evicted(in ReplayEntry entry)
    {
        LastEvictedSequence = entry.Sequence;
        LastEvictedRecordedAt = entry.RecordedAt;
    }
}
