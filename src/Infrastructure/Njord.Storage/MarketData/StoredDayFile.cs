namespace Njord.Storage.MarketData;

/// <summary>A day file found in the store: its name, which describes it, and its path.</summary>
internal sealed record StoredDayFile(DayFileName Name, string Path);
