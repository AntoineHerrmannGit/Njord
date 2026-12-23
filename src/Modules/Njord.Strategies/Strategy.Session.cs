using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Strategies;

/// <summary>What a strategy reads: the time, its instruments and its portfolio; and what it writes for its user.</summary>
public abstract partial class Strategy
{
    private IStrategyContext? _context;

    /// <summary>
    /// The outside world, for what this class gives no shortcut to. Not available in the constructor nor in the
    /// initializers of the fields: use <see cref="OnStarted"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The strategy is not started.</exception>
    protected IStrategyContext Context
        => _context ?? throw new InvalidOperationException("The strategy is not started: prepare it in OnStarted, not in its constructor.");

    /// <summary>The time: simulated in a backtest. The only clock a strategy may read.</summary>
    protected IClock Clock
        => Context.Clock;

    /// <summary>The instruments of the session.</summary>
    protected IReadOnlyList<StrategyInstrument> Instruments
        => Context.Instruments;

    /// <summary>The positions and the cash.</summary>
    protected IStrategyPortfolio Portfolio
        => Context.Portfolio;

    /// <summary>The instrument <paramref name="symbol"/> of the session.</summary>
    /// <exception cref="ArgumentException">It is not in the session.</exception>
    protected StrategyInstrument InstrumentOf(NjordSymbol symbol)
        => Instruments.FirstOrDefault(instrument => instrument.Symbol == symbol)
            ?? throw new ArgumentException($"{symbol} is not an instrument of this session.", nameof(symbol));

    /// <summary>The instrument an event is about.</summary>
    /// <exception cref="ArgumentException">It is not in the session.</exception>
    protected StrategyInstrument InstrumentOf(InstrumentId id)
        => Instruments.FirstOrDefault(instrument => instrument.Id == id)
            ?? throw new ArgumentException($"Instrument {id} is not in this session.", nameof(id));

    /// <summary>The position on <paramref name="instrument"/>, flat when nothing is held.</summary>
    protected StrategyPosition PositionOn(InstrumentId instrument)
        => Portfolio.PositionOn(instrument);

    /// <summary>The last price of <paramref name="instrument"/>; undefined before the first one.</summary>
    protected Price LastPriceOf(InstrumentId instrument)
        => Portfolio.LastPriceOf(instrument);

    /// <summary>Writes what the strategy does and why, for its user.</summary>
    protected void Log(string message)
        => Context.Log.Write(StrategyLogLevel.Information, message);

    /// <summary>Writes something the user should look at.</summary>
    protected void Warn(string message)
        => Context.Log.Write(StrategyLogLevel.Warning, message);

    /// <summary>Gives its outside world to the strategy, before its start.</summary>
    internal void Attach(IStrategyContext context)
        => _context = context;
}
