using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>A series of trades, each known when it was received, and never before the venue stamped it.</summary>
internal sealed class TradeReplaySource : SeriesReplaySource<Trade>
{
    /// <summary>Creates the source.</summary>
    public TradeReplaySource(IAsyncEnumerable<HistoryDay<Trade>> days, int position)
        : base(days, ReplayRank.Trade, position)
    {
    }

    /// <inheritdoc />
    protected override Timestamp KnownAt(in Trade marketEvent)
        => marketEvent.ReceiveTime > marketEvent.ExchangeTime ? marketEvent.ReceiveTime : marketEvent.ExchangeTime;

    /// <inheritdoc />
    protected override void Deliver(in Trade marketEvent, IReplayHandler handler)
        => handler.OnTrade(in marketEvent);
}
