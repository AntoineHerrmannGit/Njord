using Njord.Domain.MarketData;
using Njord.Strategies.Bricks.Conditions;
using Njord.Strategies.Bricks.Distances;
using Njord.Strategies.Bricks.Sizes;

namespace Njord.Strategies.Bricks;

/// <summary>
/// Describes how a <see cref="ComposedStrategy"/> trades one instrument. Everything is decided at the end of a bar, once
/// every indicator is ready.
/// </summary>
public sealed class StrategyBuilder
{
    private readonly List<Condition> _buySignals = [];
    private readonly List<Condition> _shortSignals = [];
    private readonly List<Condition> _filters = [];
    private readonly List<Condition> _longExits = [];
    private readonly List<Condition> _shortExits = [];
    private readonly List<Size> _sizes = [];
    private readonly List<Distance> _stopLosses = [];
    private readonly List<Distance> _trailingStops = [];
    private readonly List<Distance> _targets = [];

    internal StrategyBuilder(StrategyInstrument instrument)
        => Instrument = instrument;

    /// <summary>The instrument being described.</summary>
    public StrategyInstrument Instrument { get; }

    internal BarPeriod? Period { get; private set; }

    /// <summary>True when nothing was asked: the instrument is not traded.</summary>
    internal bool IsEmpty
        => !_buySignals.Concat(_shortSignals).Concat(_filters).Concat(_longExits).Concat(_shortExits).Any()
            && _sizes.Count + _stopLosses.Count + _trailingStops.Count + _targets.Count == 0;

    #region Entries

    /// <summary>The bars to decide on; needed only when the session has bars of several lengths of the instrument.</summary>
    public StrategyBuilder OnBarsOf(BarPeriod period)
    {
        Period = period;
        return this;
    }

    /// <summary>
    /// Buys when <paramref name="signal"/> is met; one of them is enough when there are several. A short position is
    /// closed first. Nothing is added to a long one.
    /// </summary>
    public StrategyBuilder BuyWhen(Condition signal)
        => Add(_buySignals, signal);

    /// <summary>
    /// Sells short when <paramref name="signal"/> is met; one of them is enough when there are several. A long position
    /// is closed first. Nothing is added to a short one.
    /// </summary>
    public StrategyBuilder SellShortWhen(Condition signal)
        => Add(_shortSignals, signal);

    /// <summary>Ignores the signals of entry unless <paramref name="filter"/> is met; all of them when there are several.</summary>
    public StrategyBuilder OnlyWhen(Condition filter)
        => Add(_filters, filter);

    /// <summary>How much is traded at each entry.</summary>
    public StrategyBuilder Trade(Size size)
        => Add(_sizes, size);

    #endregion

    #region Exits

    /// <summary>Closes the position, long or short, when <paramref name="condition"/> is met.</summary>
    public StrategyBuilder ExitWhen(Condition condition)
        => ExitLongWhen(condition).ExitShortWhen(condition);

    /// <summary>Closes a long position when <paramref name="condition"/> is met.</summary>
    public StrategyBuilder ExitLongWhen(Condition condition)
        => Add(_longExits, condition);

    /// <summary>Closes a short position when <paramref name="condition"/> is met.</summary>
    public StrategyBuilder ExitShortWhen(Condition condition)
        => Add(_shortExits, condition);

    /// <summary>Leaves a stop order in the market at this distance of the entry price; it does not move.</summary>
    public StrategyBuilder StopLoss(Distance distance)
        => Add(_stopLosses, distance);

    /// <summary>
    /// Leaves a stop order in the market at this distance of the best price since the entry. It is moved at the end of
    /// each bar, and only closer. With a <see cref="StopLoss"/>, the closest of the two counts.
    /// </summary>
    public StrategyBuilder TrailingStop(Distance distance)
        => Add(_trailingStops, distance);

    /// <summary>Leaves a limit order in the market at this distance of the entry price, on the side of the profit.</summary>
    public StrategyBuilder TakeProfit(Distance distance)
        => Add(_targets, distance);

    #endregion

    /// <summary>Places the bricks and checks that they make a strategy.</summary>
    /// <exception cref="InvalidOperationException">Something is missing or given twice; everything wrong is told together.</exception>
    internal BrickPlan Build(BrickSite site)
    {
        foreach (var brick in _buySignals.Concat(_shortSignals).Concat(_filters).Concat(_longExits).Concat(_shortExits))
        {
            site.Use(brick);
        }

        _stopLosses.ForEach(site.AddStop);
        _trailingStops.ForEach(site.AddStop);
        _targets.ForEach(site.Use);
        _sizes.ForEach(site.Use);

        var problems = FindProblems(site);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"The strategy of {Instrument.Symbol} is not complete: {string.Join(" ", problems)}");
        }

        return new BrickPlan
        {
            Period = Period,
            BuySignals = _buySignals,
            ShortSignals = _shortSignals,
            Filters = _filters,
            Size = _sizes[0],
            LongExits = _longExits,
            ShortExits = _shortExits,
            StopLoss = _stopLosses.SingleOrDefault(),
            TrailingStop = _trailingStops.SingleOrDefault(),
            Target = _targets.SingleOrDefault(),
        };
    }

    private List<string> FindProblems(BrickSite site)
    {
        var problems = new List<string>();
        if (_buySignals.Count + _shortSignals.Count == 0)
        {
            problems.Add("it never enters, for lack of BuyWhen or SellShortWhen.");
        }

        if (_sizes.Count == 0)
        {
            problems.Add("Trade does not tell how much.");
        }

        if (site.IsStopNeeded && _stopLosses.Count + _trailingStops.Count == 0)
        {
            problems.Add("a brick measures the risk, and there is no StopLoss nor TrailingStop.");
        }

        var isGivenTwice = new[] { _sizes.Count, _stopLosses.Count, _trailingStops.Count, _targets.Count }.Any(count => count > 1);
        if (isGivenTwice)
        {
            problems.Add("Trade, StopLoss, TrailingStop and TakeProfit can each be given once only.");
        }

        return problems;
    }

    private StrategyBuilder Add<TBrick>(List<TBrick> bricks, TBrick brick)
        where TBrick : Brick
    {
        ArgumentNullException.ThrowIfNull(brick);
        bricks.Add(brick);
        return this;
    }
}
