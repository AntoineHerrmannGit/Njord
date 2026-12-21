namespace Njord.Data.History;

/// <summary>A day of a load that can be read from the store: it was already stored complete, or was just downloaded.</summary>
/// <param name="Day">The UTC day.</param>
/// <param name="EventCount">Number of events of the version now stored; zero for a day when nothing happened.</param>
/// <param name="IsComplete">False while the source may still add to the day.</param>
/// <param name="WasDownloaded">True when the day was just downloaded, false when it was already stored complete.</param>
public sealed record ReadyDay(DateOnly Day, int EventCount, bool IsComplete, bool WasDownloaded);
