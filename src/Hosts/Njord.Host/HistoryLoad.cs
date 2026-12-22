using Njord.Domain.MarketData;
using Njord.Reference;

namespace Njord.Host;

/// <summary>A load of history ready to run: its instrument is known, and its days are those the instrument existed.</summary>
/// <param name="LoadId">The load.</param>
/// <param name="Instrument">The instrument.</param>
/// <param name="Series">The series, the same under every symbol of the instrument.</param>
/// <param name="Days">The days, first and last included.</param>
/// <param name="Symbols">The symbols of the instrument over these days, in order.</param>
internal sealed record HistoryLoad(
    Guid LoadId, InstrumentEntry Instrument, SeriesKey Series, DayRange Days, IReadOnlyList<SymbolPeriod> Symbols);
