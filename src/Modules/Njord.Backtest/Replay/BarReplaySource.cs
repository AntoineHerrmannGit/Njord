using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>A series of bars, each known at its end.</summary>
internal sealed class BarReplaySource : SeriesReplaySource<Bar>
{
    /// <summary>Creates the source.</summary>
    public BarReplaySource(IAsyncEnumerable<HistoryDay<Bar>> days, int position)
        : base(days, ReplayRank.Bar, position)
    {
    }

    /// <inheritdoc />
    protected override Timestamp KnownAt(in Bar marketEvent)
        => marketEvent.End;

    /// <inheritdoc />
    protected override void Deliver(in Bar marketEvent, IReplayHandler handler)
        => handler.OnBar(in marketEvent);
}
