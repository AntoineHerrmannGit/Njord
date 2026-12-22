using Njord.Serialization;

namespace Njord.Contracts.History;

/// <summary>
/// Command to the Host: make the days of an instrument readable from the data folder, downloading those it lacks
/// (DATA-04). The symbol, on its day, designates the instrument; its history then goes back under its former symbols,
/// so that <c>EQ:META.US</c> asked from 2020 covers the days it was <c>EQ:FB.US</c>. A symbol the reference does not
/// know is refused. The Host acknowledges at once, then publishes <see cref="HistoryLoadStarted"/>,
/// <see cref="HistoryDayReady"/> for each day ready and <see cref="HistoryLoadFinished"/> at the end, on the topics of
/// <see cref="HistoryTopics"/> for <paramref name="LoadId"/>. Subscribe to them before sending. The data itself never
/// travels on the bus: each process reads the days from the data folder, as traded, without any adjustment.
/// </summary>
/// <param name="LoadId">Chosen by the sender, to name the topics of this load; unique.</param>
/// <param name="Symbol">The Njord symbol of the instrument, e.g. <c>EQ:AAPL.US</c>.</param>
/// <param name="SymbolDay">The day on which <paramref name="Symbol"/> designates the instrument; null for today.</param>
/// <param name="DataType">The type of data, as named in series and files: <c>trades</c>, <c>quotes</c>, <c>bars-1m</c>…</param>
/// <param name="Source">The source, e.g. <c>MASSIVE</c>.</param>
/// <param name="FirstDay">The first UTC day, included.</param>
/// <param name="LastDay">The last UTC day, included.</param>
[BusMessage(BusMessageTypeIds.LoadHistory)]
public sealed partial record LoadHistory(
    Guid LoadId,
    string Symbol,
    DateOnly? SymbolDay,
    string DataType,
    string Source,
    DateOnly FirstDay,
    DateOnly LastDay);
