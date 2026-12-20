using System.Threading.Channels;
using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Delivery;

/// <summary>
/// Keeps every frame, in arrival order (<see cref="DeliveryMode.EveryMessage"/>), up to a bound. Once full, it refuses
/// the frames until its handler has caught up half of it: the events refused meanwhile are then reported as one gap
/// per source, in their place, after the frames received before them and before those received after; a command or
/// a request refused is answered at once by its caller. A slow handler thus never fills the memory, nor slows the
/// socket or the other subscriptions.
/// </summary>
internal sealed class OrderedQueue : ISubscriptionQueue
{
    private readonly int _limit;
    private readonly Action _onFallingBehind;
    private readonly Lock _gate = new();
    private readonly Dictionary<ProducerTopic, BusGap> _setAside = [];
    private readonly Channel<SubscriptionItem> _items = Channel.CreateUnbounded<SubscriptionItem>(
        new UnboundedChannelOptions { SingleReader = true });

    private bool _isFull;

    /// <summary>
    /// Frames waiting, which the bound applies to; gaps, few, are always admitted and not counted. A channel with a
    /// single reader does not count its items.
    /// </summary>
    private int _waitingFrames;

    /// <param name="limit">Most frames waiting for the handler.</param>
    /// <param name="onFallingBehind">Called each time the queue becomes full.</param>
    public OrderedQueue(int limit, Action onFallingBehind)
    {
        _limit = limit;
        _onFallingBehind = onFallingBehind;
    }

    public bool Enqueue(BusFrame frame)
    {
        lock (_gate)
        {
            ReportSetAsideIfCaughtUp();
            if (!_isFull && Volatile.Read(ref _waitingFrames) >= _limit)
            {
                _isFull = true;
                _onFallingBehind();
            }

            if (_isFull)
            {
                SetAside(frame.Envelope);
                return false;
            }

            return Write(new SubscriptionItem(frame, null));
        }
    }

    public void EnqueueGap(BusGap gap)
    {
        lock (_gate)
        {
            Write(new SubscriptionItem(null, gap));
        }
    }

    public bool TryDequeue(out SubscriptionItem item)
    {
        var isTaken = _items.Reader.TryRead(out item);
        if (isTaken && item.Frame != null)
        {
            Interlocked.Decrement(ref _waitingFrames);
        }

        if (Volatile.Read(ref _isFull))
        {
            lock (_gate)
            {
                ReportSetAsideIfCaughtUp();
            }
        }

        return isTaken;
    }

    public ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken)
        => _items.Reader.WaitToReadAsync(cancellationToken);

    public void Complete()
    {
        lock (_gate)
        {
            _items.Writer.TryComplete();
        }
    }

    private bool Write(SubscriptionItem item)
    {
        var isWritten = _items.Writer.TryWrite(item);
        if (isWritten && item.Frame != null)
        {
            Interlocked.Increment(ref _waitingFrames);
        }

        return isWritten;
    }

    /// <summary>Remembers the sequence numbers of an event refused, by source; nothing for a command or a request.</summary>
    private void SetAside(in BusEnvelope envelope)
    {
        if (envelope.Kind != MessageKind.Event)
        {
            return;
        }

        var source = new ProducerTopic(envelope.Producer, envelope.Topic);
        if (_setAside.TryGetValue(source, out var earlier))
        {
            _setAside[source] = earlier with { LastMissing = envelope.Sequence };
        }
        else
        {
            _setAside[source] = new BusGap(envelope.Topic, envelope.Producer, envelope.Sequence, envelope.Sequence);
        }
    }

    /// <summary>Once half of the queue is caught up, queues the gaps of the events refused, and admits frames again.</summary>
    private void ReportSetAsideIfCaughtUp()
    {
        if (!_isFull || Volatile.Read(ref _waitingFrames) > _limit / 2)
        {
            return;
        }

        foreach (var gap in _setAside.Values)
        {
            Write(new SubscriptionItem(null, gap));
        }

        _setAside.Clear();
        Volatile.Write(ref _isFull, false);
    }
}
