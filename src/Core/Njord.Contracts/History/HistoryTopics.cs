using System.Globalization;

namespace Njord.Contracts.History;

/// <summary>
/// The topics of the loads of history (docs/04-protocole-bus.md §6): the command goes to <see cref="Load"/>, the
/// events of a load to <c>history.load.&lt;id&gt;.started</c>, <c>.day</c> and <c>.finished</c>.
/// </summary>
public static class HistoryTopics
{
    /// <summary>The topic of <see cref="LoadHistory"/>, handled by the Host.</summary>
    public const string Load = "history.load";

    /// <summary>The pattern of the events of every load, e.g. for a screen that follows them all.</summary>
    public const string EveryLoad = "history.load.*.*";

    /// <summary>The topic of the <see cref="HistoryLoadStarted"/> of a load.</summary>
    public static string Started(Guid loadId)
        => $"{Of(loadId)}.started";

    /// <summary>The topic of the <see cref="HistoryDayReady"/> of a load.</summary>
    public static string DayReady(Guid loadId)
        => $"{Of(loadId)}.day";

    /// <summary>The topic of the <see cref="HistoryLoadFinished"/> of a load.</summary>
    public static string Finished(Guid loadId)
        => $"{Of(loadId)}.finished";

    /// <summary>The pattern of every event of a load.</summary>
    public static string EventsOf(Guid loadId)
        => $"{Of(loadId)}.*";

    private static string Of(Guid loadId)
        => string.Create(CultureInfo.InvariantCulture, $"{Load}.{loadId:N}");
}
