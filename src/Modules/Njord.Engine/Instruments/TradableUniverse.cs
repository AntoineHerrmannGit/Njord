using Njord.Domain.Instruments;

namespace Njord.Engine.Instruments;

/// <summary>
/// The instruments a session can trade, and those it leaves out. Built at session start from the reference data:
/// instruments that cannot be compiled are rejected and reported to the user, and trading goes on with the others.
/// </summary>
/// <param name="Specs">Hot-path table of the tradable instruments.</param>
/// <param name="TickTables">Hot-path tick tables of the tradable instruments, each distinct table stored once.</param>
/// <param name="Rejections">Instruments left out, with the reason, to be shown in the user interface.</param>
public sealed record TradableUniverse(
    InstrumentSpecTable Specs,
    TickTableSet TickTables,
    IReadOnlyList<InstrumentRejection> Rejections)
{
    /// <summary>Compiles every instrument; never fails as a whole.</summary>
    public static TradableUniverse Build(IEnumerable<Instrument> instruments)
    {
        ArgumentNullException.ThrowIfNull(instruments);
        var specs = new List<InstrumentSpec>();
        var rejections = new List<InstrumentRejection>();
        var seen = new HashSet<InstrumentId>();
        var tickTables = new TickTableCatalog();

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
            else if (InstrumentSpecCompiler.TryCompile(instrument, tickTables, out var spec, out var rejection))
            {
                specs.Add(spec);
            }
            else
            {
                rejections.Add(rejection);
            }
        }

        return new TradableUniverse(new InstrumentSpecTable(specs), tickTables.Build(), rejections);
    }
}
