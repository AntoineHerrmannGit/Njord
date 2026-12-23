using Njord.Data.History;
using Njord.Domain.MarketData;

namespace Njord.Backtest.Replay;

/// <summary>
/// Reads the days of a series one ahead of the replay: the next day is read and decoded on another thread while the
/// events of the current one are replayed. At most two days of a series are in memory.
/// </summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
internal sealed class DayReader<TEvent> : IAsyncDisposable
    where TEvent : struct, IMarketDataEvent
{
    private readonly IAsyncEnumerable<HistoryDay<TEvent>> _days;
    private CancellationTokenSource? _stop;
    private IAsyncEnumerator<HistoryDay<TEvent>>? _enumerator;
    private Task<ReadOnlyMemory<TEvent>>? _nextDay;

    /// <summary>Creates a reader; nothing is read before <see cref="Start"/>.</summary>
    public DayReader(IAsyncEnumerable<HistoryDay<TEvent>> days)
        => _days = days;

    /// <summary>Starts reading the first day.</summary>
    public void Start(CancellationToken cancellationToken)
    {
        _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _enumerator = _days.GetAsyncEnumerator(_stop.Token);
        ReadAhead(_enumerator, _stop.Token);
    }

    /// <summary>The events of the next day that has some, and starts reading the one after; empty when there is none left.</summary>
    public async ValueTask<ReadOnlyMemory<TEvent>> TakeAsync()
    {
        if (_nextDay is null || _enumerator is null || _stop is null)
        {
            throw new InvalidOperationException("The reader was not started.");
        }

        var events = await _nextDay.ConfigureAwait(false);
        if (!events.IsEmpty)
        {
            ReadAhead(_enumerator, _stop.Token);
        }

        return events;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_stop is null || _enumerator is null || _nextDay is null)
        {
            return;
        }

        // An enumerator cannot be disposed while it reads: the reading under way is cancelled, and its outcome ignored.
        await _stop.CancelAsync().ConfigureAwait(false);
        Task reading = _nextDay;
        await reading.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _enumerator.DisposeAsync().ConfigureAwait(false);
        _stop.Dispose();
    }

    private static async Task<ReadOnlyMemory<TEvent>> ReadNextDayAsync(IAsyncEnumerator<HistoryDay<TEvent>> days)
    {
        while (await days.MoveNextAsync().ConfigureAwait(false))
        {
            if (!days.Current.Events.IsEmpty)
            {
                return days.Current.Events;
            }
        }

        return ReadOnlyMemory<TEvent>.Empty;
    }

    private void ReadAhead(IAsyncEnumerator<HistoryDay<TEvent>> days, CancellationToken cancellationToken)
        => _nextDay = Task.Run(() => ReadNextDayAsync(days), cancellationToken);
}
