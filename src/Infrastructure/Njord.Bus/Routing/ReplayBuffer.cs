using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Domain.Time;

namespace Njord.Bus.Routing;

/// <summary>
/// The events the router keeps in memory, so that a client can ask again for those it missed (docs/04-protocole-bus.md
/// §9.9). Nothing goes to disk: the source of truth stays the service owning the data. The oldest event leaves first,
/// as soon as its topic holds too many events, or the buffer too many bytes, or once it is too old. The buffer never
/// guesses what a client missed: the client says where it stands, and the buffer answers with what it still has and
/// what is gone for good. The events lie as bytes in their topic (<see cref="ReplayTopic"/>), never as objects: the
/// garbage collector has nothing to walk however many events are kept (docs/04-protocole-bus.md §10.4).
/// </summary>
internal sealed class ReplayBuffer
{
    private const long NanosecondsPerTick = 100;

    private readonly BusReplayLimits _limits;
    private readonly Timestamp _startedAt;
    private readonly Lock _gate = new();
    private readonly Dictionary<ProducerTopic, ReplayHistory> _histories = [];
    private readonly Dictionary<BusTopic, ReplayTopic> _topics = [];

    /// <summary>
    /// The topics holding events, by the position of their oldest event: the oldest event of the buffer is the
    /// oldest of the first topic. A topic whose oldest event left by the bound of its topic keeps its former place
    /// until it comes first, and is then put back where it belongs; a topic emptied is dropped once it comes first.
    /// </summary>
    private readonly PriorityQueue<ReplayTopic, long> _oldestFirst = new();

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
            if (!_histories.ContainsKey(source))
            {
                _histories[source] = new ReplayHistory(source, envelope.Sequence);
            }

            if (!_topics.TryGetValue(envelope.Topic, out var topic))
            {
                topic = new ReplayTopic(envelope.Topic);
                _topics[envelope.Topic] = topic;
            }

            var size = BusFrameCodec.GetSize(frame);
            var isFirstOfItsTopic = topic.Count == 0;
            topic.Append(frame, ++_lastPosition, now, size);
            if (isFirstOfItsTopic)
            {
                _oldestFirst.Enqueue(topic, _lastPosition);
            }

            _bytes += size;
            _liveEntries++;

            if (topic.Count > _limits.MaximumEventsPerTopic)
            {
                EvictOldestOf(topic);
            }

            while (_bytes > _limits.MaximumBytes && _liveEntries > 1)
            {
                EvictOldestOf(TopicOfTheOldestEvent());
            }
        }
    }

    private void EvictOlderThan(Timestamp now)
    {
        var oldestKept = now - new TimeSpanNs(_limits.MaximumAge.Ticks * NanosecondsPerTick);
        while (_liveEntries > 0)
        {
            var topic = TopicOfTheOldestEvent();
            if (topic.Oldest.RecordedAt >= oldestKept)
            {
                return;
            }

            EvictOldestOf(topic);
        }
    }

    /// <summary>Evicts the oldest event of <paramref name="topic"/>, the oldest of its producer on that topic too.</summary>
    private void EvictOldestOf(ReplayTopic topic)
    {
        var entry = topic.RemoveOldest();
        if (topic.Count == 0)
        {
            _topics.Remove(topic.Topic);
        }

        _histories[new ProducerTopic(entry.Producer, topic.Topic)].Evicted(entry);
        _bytes -= entry.Size;
        _liveEntries--;
    }

    /// <summary>The topic of the oldest event kept; at least one event must be kept.</summary>
    private ReplayTopic TopicOfTheOldestEvent()
    {
        while (true)
        {
            _oldestFirst.TryPeek(out var topic, out var position);
            if (topic!.Count == 0)
            {
                _oldestFirst.Dequeue();
            }
            else if (topic.Oldest.Position != position)
            {
                _oldestFirst.DequeueEnqueue(topic, topic.Oldest.Position);
            }
            else
            {
                return topic;
            }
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

        var selected = new List<(long Position, byte[] Frame)>();
        var gaps = new List<BusGap>();
        lock (_gate)
        {
            EvictOlderThan(now);
            if (!request.OnlyListed && _startedAt > request.Since)
            {
                // Started after the subscription: whatever was published before is unknown to this router.
                gaps.Add(BusGap.Anything);
            }

            foreach (var topic in _topics.Values)
            {
                if (route.Pattern.Matches(topic.Topic))
                {
                    CollectEntries(topic, route, request, known, selected);
                }
            }

            foreach (var history in _histories.Values)
            {
                var isListed = known.TryGetValue(history.Source, out var lastSequence);
                if (!route.Pattern.Matches(history.Source.Topic) || (!isListed && request.OnlyListed))
                {
                    continue;
                }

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

        selected.Sort((left, right) => left.Position.CompareTo(right.Position));
        var frames = new List<BusFrame>(selected.Count);
        foreach (var (_, frame) in selected)
        {
            frames.Add(BusFrameCodec.Read(frame));
        }

        return new ReplayOutcome(frames, gaps);
    }

    private static void CollectEntries(
        ReplayTopic topic, SubscriptionRoute route, ReplayRequest request, Dictionary<ProducerTopic, long> known, List<(long Position, byte[] Frame)> selected)
    {
        for (var index = 0; index < topic.Count; index++)
        {
            var entry = topic.At(index);
            var isListed = known.TryGetValue(new ProducerTopic(entry.Producer, topic.Topic), out var lastSequence);
            if (!isListed && request.OnlyListed)
            {
                continue;
            }

            var isMissed = entry.Sequence > lastSequence && entry.RecordedAt >= request.Since;
            if (isMissed && route.Accepts(MessageKind.Event, entry.MessageType, topic.Topic))
            {
                selected.Add((entry.Position, topic.CopyOf(entry)));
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
