using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Delivery;

/// <summary>
/// A subscription inside a client: its queue and the loop that hands its frames to the handler, one at a time and in
/// order, so that a slow handler delays only its own subscription.
/// </summary>
internal sealed class LocalSubscription : IAsyncDisposable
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

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        try
        {
            await _loop.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The loop ends by cancellation: this is the normal way to stop it.
        }

        _stopping.Dispose();
    }

    private async Task RunAsync()
    {
        var cancellationToken = _stopping.Token;
        while (!cancellationToken.IsCancellationRequested)
        {
            var frame = await _queue.DequeueAsync(cancellationToken).ConfigureAwait(false);
            await _handle(frame, cancellationToken).ConfigureAwait(false);
        }
    }
}
