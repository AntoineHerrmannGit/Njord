using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>
/// The events of a series, in the order of the series, each at the instant it became known. An event never becomes
/// known before the previous one of its series: when the feed was late on one, the next ones waited behind it.
/// </summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
internal abstract class SeriesReplaySource<TEvent> : ReplaySource
    where TEvent : struct, IMarketDataEvent
{
    private readonly DayReader<TEvent> _reader;
    private readonly ReplayRank _rank;
    private readonly int _position;
    private ReadOnlyMemory<TEvent> _events;
    private int _index;
    private Timestamp _knownAt = Timestamp.MinValue;

    /// <summary>Creates the source of the series at <paramref name="position"/> in the plan.</summary>
    protected SeriesReplaySource(IAsyncEnumerable<HistoryDay<TEvent>> days, ReplayRank rank, int position)
    {
        _reader = new DayReader<TEvent>(days);
        _rank = rank;
        _position = position;
    }

    /// <inheritdoc />
    public sealed override ReplayOrder Order
        => new(_knownAt, _rank, _position);

    /// <inheritdoc />
    public sealed override void Start(CancellationToken cancellationToken)
        => _reader.Start(cancellationToken);

    /// <inheritdoc />
    public sealed override bool TryMoveNext()
    {
        if (_index + 1 >= _events.Length)
        {
            return false;
        }

        MoveTo(_index + 1);
        return true;
    }

    /// <inheritdoc />
    public sealed override async ValueTask<bool> LoadNextAsync()
    {
        _events = await _reader.TakeAsync().ConfigureAwait(false);
        if (_events.IsEmpty)
        {
            return false;
        }

        MoveTo(0);
        return true;
    }

    /// <inheritdoc />
    public sealed override void Deliver(IReplayHandler handler)
        => Deliver(in _events.Span[_index], handler);

    /// <inheritdoc />
    public sealed override ValueTask DisposeAsync()
        => _reader.DisposeAsync();

    /// <summary>When <paramref name="marketEvent"/> could be known at the earliest.</summary>
    protected abstract Timestamp KnownAt(in TEvent marketEvent);

    /// <summary>Gives <paramref name="marketEvent"/> to <paramref name="handler"/>.</summary>
    protected abstract void Deliver(in TEvent marketEvent, IReplayHandler handler);

    private void MoveTo(int index)
    {
        _index = index;
        var knownAt = KnownAt(in _events.Span[index]);
        if (knownAt > _knownAt)
        {
            _knownAt = knownAt;
        }
    }
}
