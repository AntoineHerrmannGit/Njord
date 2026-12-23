using Njord.Analytics.Indicators;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Strategies;
using Njord.Strategies.Parameters;

namespace Njord.Business.Tests.Strategies;

/// <summary>Holds 10 shares while the fast average is above the slow one.</summary>
public sealed class CrossoverStrategy : Strategy
{
    private StrategyInstrument _share = null!;
    private Sma _fast = null!;
    private Sma _slow = null!;

    [Parameter(Minimum = 1)]
    public int Fast { get; init; } = 2;

    [Parameter(Minimum = 2)]
    public int Slow { get; init; } = 4;

    protected override void OnStarted()
    {
        _share = Instruments[0];
        _fast = Follow(new Sma(Fast), _share.Id);
        _slow = Follow(new Sma(Slow), _share.Id);
    }

    protected override void OnBar(in Bar bar)
    {
        var isRising = _fast.Value > _slow.Value;
        var isFalling = _fast.Value < _slow.Value;
        if (isRising && PositionOn(_share.Id).IsFlat)
        {
            Buy(_share.Id, Quantity.FromDecimal(10m));
        }
        else if (isFalling && PositionOn(_share.Id).IsLong)
        {
            ClosePosition(_share.Id);
        }
    }
}
