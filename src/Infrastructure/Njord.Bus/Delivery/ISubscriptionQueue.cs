using Njord.Bus.Frames;

namespace Njord.Bus.Delivery;

/// <summary>The frames waiting for the handler of one subscription.</summary>
internal interface ISubscriptionQueue
{
    /// <summary>Adds a frame; never blocks the router. Ignored once the queue is complete.</summary>
    void Enqueue(BusFrame frame);

    /// <summary>Takes the next waiting frame; false when none is waiting now.</summary>
    bool TryDequeue(out BusFrame frame);

    /// <summary>Waits for a frame; false once the queue is complete and empty.</summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken);

    /// <summary>No frame will be added any more: the frames still waiting can be drained.</summary>
    void Complete();
}
