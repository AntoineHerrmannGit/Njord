namespace Njord.Backtest.Replay;

/// <summary>
/// One of the ordered sequences a replay merges: a series, or the sessions of a calendar. It stands on its current
/// event, and moves to the next one without I/O as long as it can.
/// </summary>
internal abstract class ReplaySource : IAsyncDisposable
{
    /// <summary>Place of the current event in the replay.</summary>
    public abstract ReplayOrder Order { get; }

    /// <summary>Starts reading ahead, without waiting.</summary>
    public abstract void Start(CancellationToken cancellationToken);

    /// <summary>Moves to the next event already in memory; false when there is none.</summary>
    public abstract bool TryMoveNext();

    /// <summary>
    /// Waits for more events and moves to the first of them; false when the source is over. Called first, then each
    /// time <see cref="TryMoveNext"/> returned false.
    /// </summary>
    public abstract ValueTask<bool> LoadNextAsync();

    /// <summary>Gives the current event to <paramref name="handler"/>.</summary>
    public abstract void Deliver(IReplayHandler handler);

    /// <inheritdoc />
    public abstract ValueTask DisposeAsync();
}
