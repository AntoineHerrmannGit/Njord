using Njord.Domain.Time;

namespace Njord.Data.Rates;

/// <summary>
/// Every day recorded of one curve, append-only: a day the source revised has several versions, so that a backtest can
/// be run again with the rates known then. Immutable. Loaded once, then read without any input or output.
/// </summary>
public sealed class RateCurveHistory
{
    /// <summary>
    /// How far back the curve of a day may be looked for: over a week-end or a holiday, and over the delay of the Fed,
    /// which publishes once a week.
    /// </summary>
    public const int MaximumAgeInDays = 14;

    private readonly ILookup<DateOnly, RateCurveVersion> _versionsByDay;

    /// <summary>Creates a history.</summary>
    /// <param name="id">The curve.</param>
    /// <param name="versions">Its versions, in any order.</param>
    /// <param name="lastCheck">When its source last answered; null if never.</param>
    public RateCurveHistory(RateCurveId id, IEnumerable<RateCurveVersion> versions, Timestamp? lastCheck)
    {
        ArgumentNullException.ThrowIfNull(versions);
        Id = id;
        Versions = versions.OrderBy(version => version.Day).ThenBy(version => version.KnownSince).ToList();
        LastCheck = lastCheck;
        _versionsByDay = Versions.ToLookup(version => version.Day);
    }

    /// <summary>The curve.</summary>
    public RateCurveId Id { get; }

    /// <summary>Every version, by day, then in the order Njord recorded them.</summary>
    public IReadOnlyList<RateCurveVersion> Versions { get; }

    /// <summary>When the source last answered; null if never.</summary>
    public Timestamp? LastCheck { get; }

    /// <summary>The last day recorded; null when there is none.</summary>
    public DateOnly? LastDay
        => Versions.Count == 0 ? null : Versions[^1].Day;

    /// <summary>The history of a curve nothing was ever recorded of.</summary>
    public static RateCurveHistory Empty(RateCurveId id)
        => new(id, [], null);

    /// <summary>
    /// The curve in force on <paramref name="day"/>, in its latest version: that of the day, or of the last day before
    /// it, at most <see cref="MaximumAgeInDays"/> earlier; null when there is none. The version tells its own day.
    /// </summary>
    public RateCurveVersion? FindOn(DateOnly day)
        => FindOn(day, Timestamp.MaxValue);

    /// <summary>The same curve as Njord knew it at <paramref name="asOf"/>, ignoring what it recorded later.</summary>
    public RateCurveVersion? FindOn(DateOnly day, Timestamp asOf)
    {
        for (var age = 0; age <= MaximumAgeInDays && age <= day.DayNumber; age++)
        {
            var version = _versionsByDay[day.AddDays(-age)].LastOrDefault(candidate => candidate.KnownSince <= asOf);
            if (version is not null)
            {
                return version;
            }
        }

        return null;
    }

    /// <summary>
    /// This history with what its source answered at <paramref name="now"/>: the days it lacked, and a new version of
    /// those whose figures changed. A day the source no longer gives is kept.
    /// </summary>
    /// <exception cref="ArgumentException">Two curves of <paramref name="published"/> are of the same day.</exception>
    public RateCurveHistory With(IReadOnlyList<PublishedRateCurve> published, Timestamp now)
    {
        ArgumentNullException.ThrowIfNull(published);
        var added = new List<RateCurveVersion>();
        var days = new HashSet<DateOnly>();
        foreach (var candidate in published)
        {
            if (!days.Add(candidate.Day))
            {
                throw new ArgumentException($"{Id} has two curves on {candidate.Day:yyyy-MM-dd}.", nameof(published));
            }

            var latest = _versionsByDay[candidate.Day].LastOrDefault();
            if (latest is null || !latest.Curve.HasSameFiguresAs(candidate.Curve))
            {
                added.Add(new RateCurveVersion(candidate.Day, candidate.Curve, now));
            }
        }

        return new RateCurveHistory(Id, Versions.Concat(added), now);
    }
}
