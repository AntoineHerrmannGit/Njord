using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Domain.Time;

namespace Njord.Bus.Delivery;

/// <summary>
/// Watches the sequence numbers of the events of one subscription, per producer and per topic, and applies its
/// catch-up strategy (docs/04-protocole-bus.md §9.9): an event already handed over is dropped, a jump is a gap. With
/// <see cref="CatchUpStrategy.Replay"/>, the later events of that source are held while the router is asked for the
/// missing ones, then handed over in order; what the router no longer has is reported, at its place. While the
/// connection is lost, and until the catch-up that follows the reconnection is answered, nothing is asked source by
/// source: the catch-up covers every source at once.
/// </summary>
internal sealed class SequenceTracker
{
    private readonly CatchUpStrategy _strategy;
    private readonly ISubscriptionQueue _queue;
    private readonly Action<ProducerTopic, long> _askReplay;
    private readonly Lock _gate = new();
    private readonly Dictionary<ProducerTopic, SourceProgress> _sources = [];
    private bool _isCatchingUp;

    /// <param name="strategy">What to do with the missing events.</param>
    /// <param name="queue">Where events and gaps go, in the order the handler must see them.</param>
    /// <param name="askReplay">Asks the router for the events of a source after a sequence number; answered through
    /// <see cref="CompleteReplay"/> or <see cref="AbandonReplay"/>.</param>
    public SequenceTracker(CatchUpStrategy strategy, ISubscriptionQueue queue, Action<ProducerTopic, long> askReplay)
    {
        _strategy = strategy;
        _queue = queue;
        _askReplay = askReplay;
    }

    #region Reception

    /// <summary>Takes an event received live or replayed.</summary>
    public void Accept(BusFrame frame)
    {
        if (_strategy == CatchUpStrategy.Ignore)
        {
            _queue.Enqueue(frame);
            return;
        }

        var envelope = frame.Envelope;
        var source = new ProducerTopic(envelope.Producer, envelope.Topic);
        long? askAfter = null;
        lock (_gate)
        {
            var progress = ProgressOf(source);
            if (!progress.HasStarted)
            {
                if (_isCatchingUp && _strategy == CatchUpStrategy.Replay)
                {
                    // Earlier events of this source may come with the catch-up: wait for it before starting.
                    progress.Hold(frame);
                    return;
                }

                progress.StartBefore(envelope.Sequence);
            }

            var sequence = envelope.Sequence;
            if (sequence <= progress.LastDelivered)
            {
                // Already handed over: received both live and replayed.
                return;
            }

            var isAfterHole = sequence > progress.LastDelivered + 1;
            if (isAfterHole && _strategy == CatchUpStrategy.Replay)
            {
                progress.Hold(frame);
                if (!_isCatchingUp && !progress.IsReplaying)
                {
                    progress.IsReplaying = true;
                    askAfter = progress.LastDelivered;
                }
            }
            else
            {
                if (isAfterHole)
                {
                    // Reported at once, the strategy being not to replay.
                    _queue.EnqueueGap(new BusGap(source.Topic, source.Producer, progress.LastDelivered + 1, sequence - 1));
                }

                _queue.Enqueue(frame);
                progress.AdvanceTo(sequence);
                HandOverHeld(progress);
            }
        }

        if (askAfter != null)
        {
            _askReplay(source, askAfter.Value);
        }
    }

    #endregion

    #region Catch-up after a reconnection

    /// <summary>The connection is lost: what arrives next waits for the catch-up of the reconnection.</summary>
    public void OnConnectionLost()
    {
        if (_strategy != CatchUpStrategy.Replay)
        {
            return;
        }

        lock (_gate)
        {
            _isCatchingUp = true;
        }
    }

    /// <summary>
    /// Reconnected: the request that catches up every source of the subscription, or null when its strategy does not
    /// replay. <see cref="CatchUpStrategy.ReportOnly"/> reports at once that anything may be missing.
    /// </summary>
    public ReplayRequest? BeginCatchUp(long subscriptionId, Timestamp since)
    {
        if (_strategy == CatchUpStrategy.ReportOnly)
        {
            _queue.EnqueueGap(BusGap.Anything);
            return null;
        }

        if (_strategy != CatchUpStrategy.Replay)
        {
            return null;
        }

        lock (_gate)
        {
            _isCatchingUp = true;
            var known = new List<ReplayPosition>(_sources.Count);
            foreach (var (source, progress) in _sources)
            {
                if (progress.HasStarted)
                {
                    known.Add(new ReplayPosition(source, progress.LastDelivered));
                }
            }

            return new ReplayRequest(subscriptionId, since, OnlyListed: false, known);
        }
    }

    /// <summary>
    /// The catch-up is answered: every replayed event arrived; <paramref name="gaps"/> are gone for good. When anything
    /// may be missing, that alone is reported: the service reloads everything, so the gaps of each source would only
    /// repeat it, and every source starts afresh from what it holds.
    /// </summary>
    public void CompleteCatchUp(IReadOnlyList<BusGap> gaps)
    {
        var asks = new List<(ProducerTopic Source, long After)>();
        lock (_gate)
        {
            _isCatchingUp = false;
            var isAnythingMissing = gaps.Any(gap => !gap.IsOfOneSource);
            if (isAnythingMissing)
            {
                _queue.EnqueueGap(BusGap.Anything);
            }

            foreach (var gap in gaps)
            {
                if (gap.IsOfOneSource)
                {
                    ApplyGap(ProgressOf(new ProducerTopic(gap.Producer, gap.Topic)), gap, isReported: !isAnythingMissing);
                }
            }

            foreach (var (source, progress) in _sources)
            {
                if (isAnythingMissing && progress.Held.Count > 0)
                {
                    progress.StartBefore(progress.FirstHeld);
                }

                var askAfter = Settle(progress);
                if (askAfter != null)
                {
                    asks.Add((source, askAfter.Value));
                }
            }
        }

        foreach (var (source, after) in asks)
        {
            _askReplay(source, after);
        }
    }

    #endregion

    #region Replay of one source

    /// <summary>The replay of one source is answered: every replayed event arrived; <paramref name="gaps"/> are gone for good.</summary>
    public void CompleteReplay(ProducerTopic source, IReadOnlyList<BusGap> gaps)
    {
        lock (_gate)
        {
            var progress = ProgressOf(source);
            progress.IsReplaying = false;
            foreach (var gap in gaps)
            {
                ApplyGap(progress, gap, isReported: true);
            }

            // Still a hole before the events held: the router never had them; reported rather than asked again.
            if (progress.HasStarted && progress.Held.Count > 0 && progress.FirstHeld > progress.LastDelivered + 1)
            {
                var firstHeld = progress.FirstHeld;
                _queue.EnqueueGap(new BusGap(source.Topic, source.Producer, progress.LastDelivered + 1, firstHeld - 1));
                progress.AdvanceTo(firstHeld - 1);
                HandOverHeld(progress);
            }
        }
    }

    /// <summary>The replay of one source failed, the connection being lost: the catch-up of the reconnection covers it.</summary>
    public void AbandonReplay(ProducerTopic source)
    {
        lock (_gate)
        {
            ProgressOf(source).IsReplaying = false;
        }
    }

    #endregion

    private SourceProgress ProgressOf(ProducerTopic source)
    {
        if (!_sources.TryGetValue(source, out var progress))
        {
            progress = new SourceProgress();
            _sources[source] = progress;
        }

        return progress;
    }

    /// <summary>Reports a gap at its place, unless already covered, then hands over the events held after it.</summary>
    private void ApplyGap(SourceProgress progress, BusGap gap, bool isReported)
    {
        if (isReported)
        {
            _queue.EnqueueGap(gap);
        }

        if (!progress.HasStarted)
        {
            return;
        }

        if (gap.LastMissing > 0)
        {
            progress.AdvanceTo(gap.LastMissing);
            HandOverHeld(progress);
        }
        else
        {
            progress.Restart();
        }
    }

    /// <summary>
    /// After a catch-up: starts the sources first heard during it, hands over what follows on, and returns where to ask
    /// again for a source still holding events after a hole.
    /// </summary>
    private long? Settle(SourceProgress progress)
    {
        if (progress.Held.Count == 0)
        {
            return null;
        }

        if (!progress.HasStarted)
        {
            progress.StartBefore(progress.FirstHeld);
        }

        HandOverHeld(progress);
        if (progress.Held.Count == 0 || progress.IsReplaying)
        {
            return null;
        }

        progress.IsReplaying = true;
        return progress.LastDelivered;
    }

    /// <summary>Hands over the events held that now follow on, and drops those already handed over.</summary>
    private void HandOverHeld(SourceProgress progress)
    {
        while (progress.Held.Count > 0)
        {
            var sequence = progress.FirstHeld;
            if (sequence > progress.LastDelivered + 1)
            {
                return;
            }

            var frame = progress.Held[sequence];
            progress.Held.Remove(sequence);
            if (sequence == progress.LastDelivered + 1)
            {
                _queue.Enqueue(frame);
                progress.AdvanceTo(sequence);
            }
        }
    }
}
