using System.Globalization;
using Njord.Data.History;
using Njord.Domain.Time;

namespace Njord.Storage.MarketData;

/// <summary>
/// The name of the file of one version of a day, which describes it: listing the folder of a series is its catalogue,
/// with no other file to keep in step. E.g. <c>2026-12-14.v20261214T230000000000000Z.complete.1000000.parquet</c>:
/// the day, when the version became known, whether it is complete, and its number of events.
/// </summary>
/// <param name="Day">The UTC day.</param>
/// <param name="KnownSince">When the version became known: the retrieval time of its provenance.</param>
/// <param name="IsComplete">False while the source may still add to the day.</param>
/// <param name="EventCount">Number of events in the file.</param>
internal sealed record DayFileName(DateOnly Day, Timestamp KnownSince, bool IsComplete, int EventCount)
{
    public const string Extension = ".parquet";

    private const string Complete = "complete";
    private const string Incomplete = "incomplete";

    /// <summary>The name of the file of <paramref name="version"/>.</summary>
    public static DayFileName Of(StoredDayVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new DayFileName(version.Day, version.KnownSince, version.IsComplete, version.EventCount);
    }

    /// <summary>Reads a file name; false for a file that is not a day of history.</summary>
    public static bool TryParse(string fileName, out DayFileName? name)
    {
        name = null;
        if (!fileName.EndsWith(Extension, StringComparison.Ordinal))
        {
            return false;
        }

        var parts = fileName[..^Extension.Length].Split('.');
        if (parts.Length != 4 || !parts[1].StartsWith('v'))
        {
            return false;
        }

        var isDay = DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day);
        var isTime = TimestampText.TryParseCompact(parts[1][1..], out var knownSince);
        var isCount = int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var eventCount);
        var isCompleteness = parts[2] is Complete or Incomplete;
        if (!isDay || !isTime || !isCount || !isCompleteness)
        {
            return false;
        }

        name = new DayFileName(day, knownSince, parts[2] == Complete, eventCount);
        return true;
    }

    /// <summary>What the store tells of the version without reading it.</summary>
    public StoredDayVersion Describe()
        => new(Day, KnownSince, IsComplete, EventCount);

    /// <summary>The file name.</summary>
    public override string ToString()
    {
        var completeness = IsComplete ? Complete : Incomplete;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Day:yyyy-MM-dd}.v{TimestampText.FormatCompact(KnownSince)}.{completeness}.{EventCount}{Extension}");
    }
}
