using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Delivery;

/// <summary>
/// A subscription inside a client: its queue and the loop that hands its frames to the handler, one at a time and in
/// order, so that a slow handler delays only its own subscription.
/// </summary>
internal sealed class LocalSubscription : IDisposable
{
    private readonly ISubscriptionQueue _queue;
    private readonly Func<BusFrame, CancellationToken, ValueTask> _handle;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _loop;

    /// <param name="route">What the subscription receives.</param>
    /// <param name="mode">What it keeps when its handler is slow.</param>
    /// <param name="handle">Handles one frame; its exceptions must be handled inside.</param>
    public LocalSubscription(SubscriptionRoute route, DeliveryMode mode, Func<BusFrame, CancellationToken, ValueTask> handle)
    {
        Route = route;
        _queue = mode == DeliveryMode.LatestPerTopic ? new ConflatingQueue() : new OrderedQueue();
        _handle = handle;
        _loop = Task.Run(RunAsync);
    }

    public SubscriptionRoute Route { get; }

    public void Enqueue(BusFrame frame)
        => _queue.Enqueue(frame);

    /// <summary>
    /// Stops once the handler has processed the frames already queued, within <paramref name="drainTimeout"/>. Past it,
    /// the handler is cancelled and the frames left are dropped: returns false. Never waits longer, even for a handler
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

    private async Task RunAsync()
    {
        var cancellationToken = _stopping.Token;
        while (await _queue.WaitToDequeueAsync(cancellationToken).ConfigureAwait(false))
        {
            // Once cancelled, the frames left are dropped, even if the handler ignored its cancellation.
            while (!cancellationToken.IsCancellationRequested && _queue.TryDequeue(out var frame))
            {
                await _handle(frame, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
