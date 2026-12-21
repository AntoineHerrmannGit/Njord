using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.History;

/// <summary>
/// The days of a series the store holds, with every version of each, oldest first: what is there and what is missing,
/// known without reading any event.
/// </summary>
public sealed class SeriesCoverage
{
    private readonly Dictionary<DateOnly, StoredDayVersion[]> _versionsByDay;

    /// <summary>Creates the coverage of a series.</summary>
    /// <exception cref="ArgumentException">The versions of a day are not in the order they became known.</exception>
    public SeriesCoverage(SeriesKey series, IEnumerable<StoredDayVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        Series = series;
        _versionsByDay = versions
            .GroupBy(version => version.Day)
            .ToDictionary(group => group.Key, group => group.ToArray());
        foreach (var dayVersions in _versionsByDay.Values)
        {
            for (var index = 1; index < dayVersions.Length; index++)
            {
                if (dayVersions[index].KnownSince <= dayVersions[index - 1].KnownSince)
                {
                    throw new ArgumentException($"The versions of {series} on {dayVersions[0].Day} are out of order.", nameof(versions));
                }
            }
        }
    }

    /// <summary>The series.</summary>
    public SeriesKey Series { get; }

    /// <summary>The days that have at least one version, in no particular order.</summary>
    public IEnumerable<DateOnly> Days
        => _versionsByDay.Keys;

    /// <summary>The latest version of <paramref name="day"/>, or null when the day was never stored.</summary>
    public StoredDayVersion? Latest(DateOnly day)
    {
        if (!_versionsByDay.TryGetValue(day, out var versions))
        {
            return null;
        }

        return versions[^1];
    }

    /// <summary>
    /// The version of <paramref name="day"/> that was the latest at <paramref name="asOf"/>, or null when the day was
    /// not known yet.
    /// </summary>
    public StoredDayVersion? AsOf(DateOnly day, Timestamp asOf)
    {
        if (!_versionsByDay.TryGetValue(day, out var versions))
        {
            return null;
        }

        StoredDayVersion? found = null;
        foreach (var version in versions)
        {
            if (version.KnownSince <= asOf)
            {
                found = version;
            }
        }

        return found;
    }

    /// <summary>Every version of <paramref name="day"/>, oldest first; empty when the day was never stored.</summary>
    public IReadOnlyList<StoredDayVersion> VersionsOf(DateOnly day)
    {
        if (!_versionsByDay.TryGetValue(day, out var versions))
        {
            return [];
        }

        return versions;
    }
}
