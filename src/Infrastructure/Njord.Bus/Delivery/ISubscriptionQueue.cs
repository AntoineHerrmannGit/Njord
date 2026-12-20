using Njord.Bus.Frames;

namespace Njord.Bus.Delivery;

/// <summary>The frames waiting for the handler of one subscription.</summary>
internal interface ISubscriptionQueue
{
    /// <summary>Adds a frame; never blocks the router.</summary>
    void Enqueue(BusFrame frame);

    /// <summary>The next frame, waiting for one if needed.</summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    ValueTask<BusFrame> DequeueAsync(CancellationToken cancellationToken);
}
