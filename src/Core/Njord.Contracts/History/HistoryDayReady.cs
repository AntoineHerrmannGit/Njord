using Njord.Serialization;

namespace Njord.Contracts.History;

/// <summary>
/// A day of a load can be read from the data folder: it was already stored complete, or was just downloaded. Days that
/// had not started when the load ran are never ready.
/// </summary>
/// <param name="LoadId">The load, as named by <see cref="LoadHistory.LoadId"/>.</param>
/// <param name="Day">The UTC day.</param>
/// <param name="EventCount">Number of events stored; zero for a day when nothing happened.</param>
/// <param name="IsComplete">False while the source may still add to the day; a later load downloads it again.</param>
/// <param name="WasDownloaded">True when the day was just downloaded, false when it was already stored.</param>
[BusMessage(BusMessageTypeIds.HistoryDayReady)]
public sealed partial record HistoryDayReady(Guid LoadId, DateOnly Day, int EventCount, bool IsComplete, bool WasDownloaded);
