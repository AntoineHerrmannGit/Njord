using Njord.Bus.Frames;

namespace Njord.Bus.Delivery;

/// <summary>The frames, and gaps, waiting for the handler of one subscription.</summary>
internal interface ISubscriptionQueue
{
    /// <summary>
    /// Adds a frame; never blocks the router. False when the queue is full and the frame was refused: an event is
    /// then reported as a gap later, a command or a request must be answered at once. Ignored once the queue is
    /// complete.
    /// </summary>
    bool Enqueue(BusFrame frame);

    /// <summary>Adds a gap after the frames already queued; never dropped by conflation. Ignored once the queue is complete.</summary>
    void EnqueueGap(BusGap gap);

    /// <summary>Takes the next waiting item; false when none is waiting now.</summary>
    bool TryDequeue(out SubscriptionItem item);

    /// <summary>Waits for an item; false once the queue is complete and empty.</summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken);

    /// <summary>Nothing will be added any more: the items still waiting can be drained.</summary>
    void Complete();
}
