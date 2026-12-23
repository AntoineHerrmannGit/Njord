/// <summary>
/// Buys a share that fell quickly while still in a rising trend, and sells it once it recovered. Written with events
/// rather than bricks, to show both ways.
/// </summary>
public sealed class Pullback : Strategy
{
    private Rsi _speed = null!;
    private Sma _trend = null!;
    private StrategyInstrument _share = null!;

    [Parameter(Description = "Share traded.")]
    public required NjordSymbol Symbol { get; init; }

    [Parameter(Description = "Bars of the average that tells the trend.", Minimum = 2)]
    public int Trend { get; init; } = 200;

    [Parameter(Description = "Bars of the RSI.", Minimum = 2)]
    public int Speed { get; init; } = 2;

    [Parameter(Description = "RSI under which to buy.", Minimum = 0, Maximum = 100)]
    public double Oversold { get; init; } = 10;

    [Parameter(Description = "RSI over which to sell.", Minimum = 0, Maximum = 100)]
    public double Recovered { get; init; } = 60;

    [Parameter(Description = "Part of the portfolio invested.", Minimum = 0.01, Maximum = 1)]
    public double Invested { get; init; } = 0.5;

    protected override IEnumerable<string> CheckParameters()
    {
        if (Recovered <= Oversold)
        {
            yield return "recovered must be above oversold.";
        }
    }

    protected override void OnStarted()
    {
        _share = InstrumentOf(Symbol);
        _trend = Follow(new Sma(Trend), _share.Id);
        _speed = Follow(new Rsi(Speed), _share.Id);
    }

    protected override void OnBar(in Bar bar)
    {
        if (bar.Instrument != _share.Id || !_trend.IsReady || !_speed.IsReady)
        {
            return;
        }

        var isHeld = !PositionOn(_share.Id).IsFlat;
        if (isHeld && _speed.Value > Recovered)
        {
            ClosePosition(_share.Id);
        }
        else if (!isHeld && _speed.Value < Oversold && bar.Close.ToDouble() > _trend.Value)
        {
            Invest(bar.Close);
        }
    }

    private void Invest(Price price)
    {
        var portfolio = Portfolio.TotalValue;
        if (portfolio is null)
        {
            Warn("The value of the portfolio is unknown: nothing is bought.");
            return;
        }

        var quantity = _share.RoundToLots(Quantity.FromDouble((double)portfolio.Value.Amount * Invested / price.ToDouble()));
        if (quantity > Quantity.Zero)
        {
            Buy(_share.Id, quantity);
        }
    }
}
