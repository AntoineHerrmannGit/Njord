using Njord.Analytics.Indicators;
using Njord.Domain.MarketData;
using Njord.Strategies.Bricks.Distances;

namespace Njord.Strategies.Bricks;

/// <summary>Where the bricks of one instrument are: what they can read, and what they rely on.</summary>
public sealed class BrickSite
{
    private readonly Action<Indicator> _follow;

    /// <summary>In the order of their updates: a brick comes after those it relies on.</summary>
    private readonly List<Brick> _bricks = [];
    private readonly List<Indicator> _indicators = [];
    private readonly List<Distance> _stops = [];

    internal BrickSite(StrategyInstrument instrument, IStrategyPortfolio portfolio, Action<Indicator> follow)
    {
        Instrument = instrument;
        Portfolio = portfolio;
        _follow = follow;
    }

    /// <summary>The instrument traded.</summary>
    public StrategyInstrument Instrument { get; }

    /// <summary>The positions and the cash.</summary>
    public IStrategyPortfolio Portfolio { get; }

    /// <summary>What is held of the instrument, and since when.</summary>
    public HeldPosition Position { get; } = new();

    /// <summary>True once every indicator has a value: nothing is traded before.</summary>
    internal bool IsReady
        => _indicators.TrueForAll(indicator => indicator.IsReady);

    /// <summary>True when a brick has no meaning without a stop.</summary>
    internal bool IsStopNeeded { get; private set; }

    /// <summary>Relies on a brick; it can be shared by several others.</summary>
    /// <exception cref="InvalidOperationException">It already serves another instrument.</exception>
    public void Use(Brick brick)
    {
        ArgumentNullException.ThrowIfNull(brick);
        if (brick.PlaceIn(this))
        {
            brick.Connect(this);
            _bricks.Add(brick);
        }
    }

    /// <summary>
    /// Relies on an indicator; it can be shared by several bricks. It follows the bars of the instrument, unless the
    /// strategy already follows it, for example on an index.
    /// </summary>
    public void Use(Indicator indicator)
    {
        ArgumentNullException.ThrowIfNull(indicator);
        if (!_indicators.Exists(used => ReferenceEquals(used, indicator)))
        {
            _follow(indicator);
            _indicators.Add(indicator);
        }
    }

    /// <summary>Tells that the brick has no meaning without a stop: the strategy is then refused when it has none.</summary>
    public void NeedStop()
        => IsStopNeeded = true;

    /// <summary>
    /// The distance between a position entered at <paramref name="price"/> and its closest stop: what is lost on each
    /// unit when it is reached. <see cref="double.NaN"/> without stop.
    /// </summary>
    public double StopDistanceAt(double price)
        => _stops.Count == 0 ? double.NaN : _stops.Min(stop => stop.At(price));

    internal void AddStop(Distance distance)
    {
        Use(distance);
        _stops.Add(distance);
    }

    internal void Update(in Bar bar)
    {
        foreach (var brick in _bricks)
        {
            brick.Update(in bar);
        }
    }
}
