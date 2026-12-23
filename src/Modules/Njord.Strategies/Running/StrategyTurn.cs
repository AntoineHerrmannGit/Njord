namespace Njord.Strategies.Running;

/// <summary>
/// Knows whether the strategy is being told of an event, and on which thread. Orders are only taken then: sent from
/// another thread, their order would change from one run to the next.
/// </summary>
internal sealed class StrategyTurn
{
    private const int NoThread = 0;

    /// <summary>The thread that handles an event; read by the other threads of the strategy to be refused.</summary>
    private volatile int _thread = NoThread;

    /// <summary>
    /// An event starts. It may start inside another one: an order rejected at once is told before the method that sent
    /// it returns.
    /// </summary>
    /// <returns>What to give back to <see cref="End"/>.</returns>
    public int Begin()
    {
        var outer = _thread;
        _thread = Environment.CurrentManagedThreadId;
        return outer;
    }

    /// <summary>The event is over.</summary>
    /// <param name="outer">What <see cref="Begin"/> gave.</param>
    public void End(int outer)
        => _thread = outer;

    /// <summary>Refuses to act outside an event.</summary>
    /// <exception cref="InvalidOperationException">No event is being handled on this thread.</exception>
    public void Check()
    {
        if (_thread != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException(
                "A strategy can only act on its orders and positions while it handles an event, on the thread of this event.");
        }
    }
}
