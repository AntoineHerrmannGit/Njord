using Njord.Domain.Instruments;
using Njord.Serialization;

namespace Njord.Contracts.History;

/// <summary>
/// A load of history starts: the first message published for it. It tells the instrument under which the days are read
/// from the data folder, the days it covers, and the symbols it had over them, whose limits are the days to join.
/// </summary>
/// <param name="LoadId">The load, as named by <see cref="LoadHistory.LoadId"/>.</param>
/// <param name="Instrument">The instrument, the same under all its symbols.</param>
/// <param name="FirstDay">The first day loaded: the one asked, or the first day of the instrument if later.</param>
/// <param name="LastDay">The last day loaded: the one asked, or the last day of the instrument if earlier.</param>
/// <param name="Symbols">The symbols of the instrument over these days, in order.</param>
[BusMessage(BusMessageTypeIds.HistoryLoadStarted)]
public sealed partial record HistoryLoadStarted(
    Guid LoadId,
    InstrumentId Instrument,
    DateOnly FirstDay,
    DateOnly LastDay,
    IReadOnlyList<HistorySymbolPeriod> Symbols);
