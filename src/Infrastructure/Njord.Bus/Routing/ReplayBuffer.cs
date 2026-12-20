using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Domain.Time;

namespace Njord.Bus.Routing;

/// <summary>
/// The events the router keeps in memory, so that a client can ask again for those it missed (docs/04-protocole-bus.md
/// §9.9). Nothing goes to disk: the source of truth stays the service owning the data. The oldest event leaves first,
/// as soon as its topic holds too many events, or the buffer too many bytes, or once it is too old. The buffer never
/// guesses what a client missed: the client says where it stands, and the buffer answers with what it still has and
/// what is gone for good.
/// </summary>
internal sealed class ReplayBuffer
{
    /// <summary>Evicted entries left in the arrival queue, past which it is rebuilt without them.</summary>
    private const int CompactionThreshold = 1024;

    private const long NanosecondsPerTick = 100;

    private readonly BusReplayLimits _limits;
    private readonly Timestamp _startedAt;
    private readonly Lock _gate = new();
    private readonly Dictionary<ProducerTopic, ReplayHistory> _histories = [];
    private readonly Dictionary<BusTopic, Queue<ReplayEntry>> _topics = [];
    private Queue<ReplayEntry> _arrivals = new();
    private long _lastPosition;
    private long _bytes;
    private int _liveEntries;

    /// <param name="limits">Bounds of the buffer.</param>
    /// <param name="startedAt">When the router started: it knows nothing of the events published before.</param>
    public ReplayBuffer(BusReplayLimits limits, Timestamp startedAt)
    {
        _limits = limits;
        _startedAt = startedAt;
    }

    #region Recording

    /// <summary>Keeps an event the router is about to route; other kinds of messages are never replayed.</summary>
    public void Record(BusFrame frame, Timestamp now)
    {
        var envelope = frame.Envelope;
        if (envelope.Kind != MessageKind.Event)
        {
            return;
        }

        var source = new ProducerTopic(envelope.Producer, envelope.Topic);
        lock (_gate)
        {
            EvictOlderThan(now);
            if (!_histories.TryGetValue(source, out var history))
            {
                history = new ReplayHistory(source, envelope.Sequence);
                _histories[source] = history;
            }

            if (!_topics.TryGetValue(envelope.Topic, out var topic))
            {
                topic = new Queue<ReplayEntry>();
                _topics[envelope.Topic] = topic;
            }

            var entry = new ReplayEntry(frame, ++_lastPosition, now, BusFrameCodec.GetSize(frame));
            history.Entries.Enqueue(entry);
            topic.Enqueue(entry);
            _arrivals.Enqueue(entry);
            _bytes += entry.Size;
            _liveEntries++;

            if (topic.Count > _limits.MaximumEventsPerTopic)
            {
                Evict(topic.Peek());
            }

            while (_bytes > _limits.MaximumBytes && _liveEntries > 1)
            {
                Evict(OldestLiveEntry());
            }

            CompactIfNeeded();
        }
    }

    private void EvictOlderThan(Timestamp now)
    {
        var oldestKept = now - new TimeSpanNs(_limits.MaximumAge.Ticks * NanosecondsPerTick);
        while (_liveEntries > 0 && OldestLiveEntry().RecordedAt < oldestKept)
        {
            Evict(OldestLiveEntry());
        }
    }

    /// <summary>Evicts <paramref name="entry"/>, the oldest of its topic and of its producer on that topic.</summary>
    private void Evict(ReplayEntry entry)
    {
        var envelope = entry.Frame!.Envelope;
        var topic = _topics[envelope.Topic];
        topic.Dequeue();
        if (topic.Count == 0)
        {
            _topics.Remove(envelope.Topic);
        }

        _histories[new ProducerTopic(envelope.Producer, envelope.Topic)].EvictOldest(entry);
        entry.Evict();
        _bytes -= entry.Size;
        _liveEntries--;
    }

    private ReplayEntry OldestLiveEntry()
    {
        while (_arrivals.Peek().IsEvicted)
        {
            _arrivals.Dequeue();
        }

        return _arrivals.Peek();
    }

    /// <summary>Drops the entries evicted by the bound of their topic, once they outnumber the live ones.</summary>
    private void CompactIfNeeded()
    {
        var evicted = _arrivals.Count - _liveEntries;
        if (evicted > CompactionThreshold && evicted > _liveEntries)
        {
            _arrivals = new Queue<ReplayEntry>(_arrivals.Where(entry => !entry.IsEvicted));
        }
    }

    #endregion

    #region Replay

    /// <summary>
    /// The events of the buffer <paramref name="route"/> did not receive, according to <paramref name="request"/>, and
    /// those gone for good.
    /// </summary>
    public ReplayOutcome Collect(SubscriptionRoute route, ReplayRequest request, Timestamp now)
    {
        var known = new Dictionary<ProducerTopic, long>(request.Known.Count);
        foreach (var position in request.Known)
        {
            known[position.Source] = position.LastSequence;
        }

        var entries = new List<ReplayEntry>();
        var gaps = new List<BusGap>();
        lock (_gate)
        {
            EvictOlderThan(now);
            if (!request.OnlyListed && _startedAt > request.Since)
            {
                // Started after the subscription: whatever was published before is unknown to this router.
                gaps.Add(BusGap.Anything);
            }

            foreach (var history in _histories.Values)
            {
                if (!route.Pattern.Matches(history.Source.Topic))
                {
                    continue;
                }

                var isListed = known.TryGetValue(history.Source, out var lastSequence);
                if (!isListed && request.OnlyListed)
                {
                    continue;
                }

                CollectEntries(history, route, lastSequence, request.Since, entries);
                var gap = MissingOf(history, lastSequence, request.Since);
                if (gap != null)
                {
                    gaps.Add(gap);
                }
            }

            foreach (var (source, lastSequence) in known)
            {
                var isUnknownHere = !_histories.ContainsKey(source);
                if (isUnknownHere && _startedAt > request.Since)
                {
                    // Never heard of since this router started: what came after the client's position may be lost.
                    gaps.Add(new BusGap(source.Topic, source.Producer, lastSequence + 1, 0));
                }
            }
        }

        entries.Sort((left, right) => left.Position.CompareTo(right.Position));
        return new ReplayOutcome(entries.Select(entry => entry.Frame!).ToList(), gaps);
    }

    private static void CollectEntries(ReplayHistory history, SubscriptionRoute route, long lastSequence, Timestamp since, List<ReplayEntry> entries)
    {
        foreach (var entry in history.Entries)
        {
            var isMissed = entry.Sequence > lastSequence && entry.RecordedAt >= since;
            if (isMissed && route.Accepts(entry.Frame!.Envelope))
            {
                entries.Add(entry);
            }
        }
    }

    /// <summary>The events after <paramref name="lastSequence"/> this buffer cannot give back any more, if any.</summary>
    private BusGap? MissingOf(ReplayHistory history, long lastSequence, Timestamp since)
    {
        long lastMissing = 0;

        // Published before this router started, while the subscription already ran: never recorded here.
        var isBeforeStart = lastSequence + 1 < history.FirstSequence && _startedAt > since;
        if (isBeforeStart)
        {
            lastMissing = history.FirstSequence - 1;
        }

        // Recorded while the subscription ran, then evicted.
        var isEvicted = history.LastEvictedSequence > lastSequence && history.LastEvictedRecordedAt >= since;
        if (isEvicted)
        {
            lastMissing = Math.Max(lastMissing, history.LastEvictedSequence);
        }

        if (lastMissing <= lastSequence)
        {
            return null;
        }

        return new BusGap(history.Source.Topic, history.Source.Producer, lastSequence + 1, lastMissing);
    }

    #endregion
}
