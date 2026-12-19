using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Time;

namespace Njord.Engine.Instruments;

/// <summary>
/// The instruments a session can trade, and those it leaves out. Built at session start from the reference data:
/// instruments that cannot be compiled are rejected and reported to the user, and trading goes on with the others.
/// </summary>
/// <param name="Specs">Hot-path table of the tradable instruments.</param>
/// <param name="TickTables">Hot-path tick tables of the tradable instruments, each distinct table stored once.</param>
/// <param name="Sessions">Hot-path trading sessions of the tradable instruments, each distinct calendar stored once.</param>
/// <param name="Rejections">Instruments left out, with the reason, to be shown in the user interface.</param>
public sealed record TradableUniverse(
    InstrumentSpecTable Specs,
    TickTableSet TickTables,
    TradingSessionSet Sessions,
    IReadOnlyList<InstrumentRejection> Rejections)
{
    /// <summary>
    /// Compiles every instrument, with the trading sessions from <paramref name="firstTradingDay"/> to
    /// <paramref name="lastTradingDay"/> included (the day of a live session, or the period of a backtest); never fails
    /// as a whole.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="lastTradingDay"/> is before <paramref name="firstTradingDay"/>.</exception>
    public static TradableUniverse Build(IEnumerable<Instrument> instruments, DateOnly firstTradingDay, DateOnly lastTradingDay)
    {
        ArgumentNullException.ThrowIfNull(instruments);
        var specs = new List<InstrumentSpec>();
        var rejections = new List<InstrumentRejection>();
        var seen = new HashSet<InstrumentId>();
        var tickTables = new TickTableCatalog();
        var calendars = new TradingCalendarCatalog();

        foreach (var instrument in instruments)
        {
            if (!seen.Add(instrument.Id))
            {
                rejections.Add(new InstrumentRejection(
                    instrument.Id,
                    instrument.Name,
                    InstrumentRejectionReason.DuplicateInstrument,
                    "Another instrument has the same identifier."));
            }
            else if (InstrumentSpecCompiler.TryCompile(instrument, tickTables, calendars, out var spec, out var rejection))
            {
                specs.Add(spec);
            }
            else
            {
                rejections.Add(rejection);
            }
        }

        var sessions = calendars.Build(firstTradingDay, lastTradingDay);
        return new TradableUniverse(new InstrumentSpecTable(specs), tickTables.Build(), sessions, rejections);
    }

    /// <summary>
    /// True when <paramref name="spec"/> can trade at <paramref name="time"/>: not expired nor delisted, and its market
    /// in session. No allocation, for the hot path.
    /// </summary>
    public bool IsTradableAt(in InstrumentSpec spec, Timestamp time)
        => spec.IsTradableAt(time) && Sessions.IsOpen(spec.Calendar, time);
}
