using Njord.Domain.Instruments;
using Njord.Serialization;

namespace Njord.Contracts.History;

/// <summary>
/// Command to the Host: make the days of a series readable from the data folder, downloading those it lacks (DATA-04).
/// The Host acknowledges at once, then publishes <see cref="HistoryDayReady"/> for each day ready and
/// <see cref="HistoryLoadFinished"/> at the end, on the topics of <see cref="HistoryTopics"/> for
/// <paramref name="LoadId"/>. Subscribe to them before sending. The data itself never travels on the bus: each
/// process reads the days from the data folder.
/// </summary>
/// <param name="LoadId">Chosen by the sender, to name the topics of this load; unique.</param>
/// <param name="Instrument">The instrument.</param>
/// <param name="DataType">The type of data, as named in series and files: <c>trades</c>, <c>quotes</c>, <c>bars-1m</c>…</param>
/// <param name="Source">The source, e.g. <c>MASSIVE</c>.</param>
/// <param name="FirstDay">The first UTC day, included.</param>
/// <param name="LastDay">The last UTC day, included.</param>
[BusMessage(BusMessageTypeIds.LoadHistory)]
public sealed partial record LoadHistory(
    Guid LoadId,
    InstrumentId Instrument,
    string DataType,
    string Source,
    DateOnly FirstDay,
    DateOnly LastDay);
