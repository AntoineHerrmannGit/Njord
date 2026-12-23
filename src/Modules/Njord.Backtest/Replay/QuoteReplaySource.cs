using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>A series of quotes, each known when it was received, and never before the venue stamped it.</summary>
internal sealed class QuoteReplaySource : SeriesReplaySource<Quote>
{
    /// <summary>Creates the source.</summary>
    public QuoteReplaySource(IAsyncEnumerable<HistoryDay<Quote>> days, int position)
        : base(days, ReplayRank.Quote, position)
    {
    }

    /// <inheritdoc />
    protected override Timestamp KnownAt(in Quote marketEvent)
        => marketEvent.ReceiveTime > marketEvent.ExchangeTime ? marketEvent.ReceiveTime : marketEvent.ExchangeTime;

    /// <inheritdoc />
    protected override void Deliver(in Quote marketEvent, IReplayHandler handler)
        => handler.OnQuote(in marketEvent);
}
