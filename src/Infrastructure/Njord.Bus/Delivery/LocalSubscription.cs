using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Domain.Time;

namespace Njord.Bus.Delivery;

/// <summary>
/// A subscription inside a client: its queue and the loop that hands its frames to the handler, one at a time and in
/// order, so that a slow handler delays only its own subscription. A subscription to events also watches their
/// sequence numbers and catches up what it missed.
/// </summary>
internal sealed class LocalSubscription : IDisposable
{
    private readonly ISubscriptionQueue _queue;
    private readonly SequenceTracker? _tracker;
    private readonly Func<BusFrame, CancellationToken, ValueTask> _handle;
    private readonly Func<BusGap, CancellationToken, ValueTask> _handleGap;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _loop;

    /// <param name="route">What the subscription receives.</param>
    /// <param name="options">What it keeps when its handler is slow, and what it does with the events it missed.</param>
    /// <param name="since">When it began: nothing published before is for it.</param>
    /// <param name="handle">Handles one frame; its exceptions must be handled inside.</param>
    /// <param name="handleGap">Handles one gap; its exceptions must be handled inside.</param>
    /// <param name="askReplay">Asks the router for the events of a source after a sequence number.</param>
    /// <param name="onFallingBehind">Called each time the queue becomes full and starts refusing messages.</param>
    public LocalSubscription(
        SubscriptionRoute route,
        SubscriptionOptions options,
        Timestamp since,
        Func<BusFrame, CancellationToken, ValueTask> handle,
        Func<BusGap, CancellationToken, ValueTask> handleGap,
        Action<LocalSubscription, ProducerTopic, long> askReplay,
        Action onFallingBehind)
    {
        Route = route;
        Since = since;
        _queue = options.Mode == DeliveryMode.LatestPerTopic
            ? new ConflatingQueue()
            : new OrderedQueue(options.MaximumQueuedMessages, onFallingBehind);
        if (route.Kind == MessageKind.Event)
        {
            _tracker = new SequenceTracker(options.CatchUp, _queue, (source, after) => askReplay(this, source, after));
        }

        _handle = handle;
        _handleGap = handleGap;
        _loop = Task.Run(RunAsync);
    }

    public SubscriptionRoute Route { get; }

    /// <summary>When the subscription began.</summary>
    public Timestamp Since { get; }

    #region Reception

    /// <summary>
    /// Takes a frame routed to the subscription. False when its queue is full and refused the frame: a command or a
    /// request must then be answered at once; an event is reported as a gap later.
    /// </summary>
    public bool Accept(BusFrame frame)
    {
        if (_tracker == null)
        {
            return _queue.Enqueue(frame);
        }

        _tracker.Accept(frame);
        return true;
    }

    private async Task RunAsync()
    {
        var cancellationToken = _stopping.Token;
        while (await _queue.WaitToDequeueAsync(cancellationToken).ConfigureAwait(false))
        {
            // Once cancelled, the items left are dropped, even if the handler ignored its cancellation.
            while (!cancellationToken.IsCancellationRequested && _queue.TryDequeue(out var item))
            {
                if (item.Gap == null)
                {
                    await _handle(item.Frame!, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await _handleGap(item.Gap, cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    #endregion

    #region Catch-up

    /// <summary>The connection to the router is lost.</summary>
    public void OnConnectionLost()
        => _tracker?.OnConnectionLost();

    /// <summary>Reconnected: what to ask the router for, or null when nothing is to be asked.</summary>
    public ReplayRequest? BeginCatchUp()
        => _tracker?.BeginCatchUp(Route.Id, Since);

    public void CompleteCatchUp(IReadOnlyList<BusGap> gaps)
        => _tracker?.CompleteCatchUp(gaps);

    public void CompleteReplay(ProducerTopic source, IReadOnlyList<BusGap> gaps)
        => _tracker?.CompleteReplay(source, gaps);

    public void AbandonReplay(ProducerTopic source)
        => _tracker?.AbandonReplay(source);

    #endregion

    #region Shutdown

    /// <summary>
    /// Stops once the handler has processed the items already queued, within <paramref name="drainTimeout"/>. Past it,
    /// the handler is cancelled and the items left are dropped: returns false. Never waits longer, even for a handler
    /// that ignores its cancellation.
    /// </summary>
    public async Task<bool> StopAsync(TimeSpan drainTimeout, TimeProvider timeProvider)
    {
        _queue.Complete();
        var isDrained = true;
        try
        {
            await _loop.WaitAsync(drainTimeout, timeProvider).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            isDrained = false;
        }

        await _stopping.CancelAsync().ConfigureAwait(false);
        return isDrained;
    }

    /// <summary>Releases the cancellation of the handler, once stopped: a handler still running sees it cancelled.</summary>
    public void Dispose()
        => _stopping.Dispose();

    #endregion
}
