using Njord.Backtest.Preparation;
using Njord.Backtest.Replay;
using Njord.Backtest.Results;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Engine.Instruments;
using Njord.Engine.Trading;
using Njord.Execution.Simulation;
using Njord.Portfolio;

namespace Njord.Backtest.Running;

/// <summary>A backtest that was checked, and whose data is all there. It runs once, with one agent.</summary>
public sealed class PreparedBacktest
{
    private readonly TradableUniverse _universe;
    private readonly MarketReplay _replay;
    private readonly StandardFillModel _fillModel;
    private readonly CommissionModel _costModel;

    /// <summary>Creates the backtest.</summary>
    /// <exception cref="ArgumentException">A setting of the fills or of the commissions is out of range.</exception>
    internal PreparedBacktest(BacktestDefinition definition, TradableUniverse universe, MarketReplay replay)
    {
        Definition = definition;
        _universe = universe;
        _replay = replay;
        _fillModel = new StandardFillModel(universe.TickTables, definition.Fills);
        _costModel = new CommissionModel(definition.Commissions);
    }

    /// <summary>What it runs.</summary>
    public BacktestDefinition Definition { get; }

    /// <summary>Runs the whole period with <paramref name="agent"/>, as the other overload, without telling its progress.</summary>
    /// <exception cref="InvalidOperationException">The backtest already ran.</exception>
    public Task<BacktestResult> RunAsync(ITradingAgent agent, CancellationToken cancellationToken)
        => RunAsync(agent, progress: null, cancellationToken);

    /// <summary>
    /// Runs the whole period with <paramref name="agent"/>, telling each day it reaches to <paramref name="progress"/>. An exception of the agent stops the backtest and comes out
    /// unchanged.
    /// </summary>
    /// <exception cref="InvalidOperationException">The backtest already ran.</exception>
    public async Task<BacktestResult> RunAsync(ITradingAgent agent, IProgress<BacktestProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(agent);
        var clock = _replay.Clock;
        var portfolio = new TradingPortfolio(_universe.Specs, CurrencyTable.Iso4217, Definition.InitialCash);
        var recorder = new BacktestRecorder(portfolio, clock);
        var session = new AgentSession(_universe, TradedInstruments(), portfolio, Definition.Derivatives, agent, clock, recorder, recorder);
        var venue = new SimulatedVenue(
            session.Orders,
            _universe.Specs,
            _universe.Sessions,
            _fillModel,
            _costModel,
            new VenueSettings(Definition.PriceSeries.ToDictionary(pair => pair.Key, pair => pair.Value.Type), Definition.OrderDelay));
        var loop = new BacktestLoop(Definition, _universe, portfolio, session, venue, recorder, agent, clock, progress);

        session.Start();
        await _replay.RunAsync(loop, cancellationToken).ConfigureAwait(false);
        loop.End();

        var initialEquity = CurrencyTable.Iso4217.ToSettlement(Definition.InitialCash);
        var statistics = PerformanceAnalysis.Analyse(initialEquity.Amount, Definition.Days, recorder.Equity, recorder.RoundTrips);
        var finalPositions = portfolio.Positions.Where(position => position.IsOpen).ToList();
        return new BacktestResult(initialEquity, recorder.Equity, recorder.RoundTrips, finalPositions, recorder.Journal, statistics);
    }

    private List<Instrument> TradedInstruments()
        => Definition.Instruments.Where(instrument => _universe.Specs.TryGetSlot(instrument.Id, out _)).ToList();
}
