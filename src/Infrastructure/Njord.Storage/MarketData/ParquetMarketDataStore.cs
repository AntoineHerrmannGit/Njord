using System.Globalization;
using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Storage.Backends;

namespace Njord.Storage.MarketData;

/// <summary>
/// The local history in Parquet files (architecture §7.1, docs/05-format-market-data.md): one file per version of a
/// day, under <c>marketdata/&lt;type&gt;/&lt;source&gt;/&lt;instrument&gt;/&lt;year&gt;/</c>, whose names are the
/// catalogue. Files appear whole by renaming, so other processes can read while the Host writes; an incomplete version
/// replaced is deleted after its successor appears, and a leftover of a crash is ignored.
/// </summary>
/// <remarks>The Parquet library has no asynchronous I/O: files are written and read on the calling thread.</remarks>
public sealed class ParquetMarketDataStore : IMarketDataStore
{
    private const string RootFolder = "marketdata";
    private const int ReadAttempts = 3;

    private readonly IStorageBackend _backend;
    private readonly Lock _writeGate = new();

    /// <summary>Creates a store over <paramref name="backend"/>.</summary>
    public ParquetMarketDataStore(IStorageBackend backend)
    {
        _backend = backend;
    }

    #region Catalogue

    /// <inheritdoc />
    /// <remarks>
    /// A series is a folder <c>&lt;type&gt;/&lt;source&gt;/&lt;instrument&gt;</c> holding at least one day file;
    /// folders that name no series, e.g. made by hand, are ignored.
    /// </remarks>
    public Task<IReadOnlyList<SeriesKey>> ListSeriesAsync(CancellationToken cancellationToken)
    {
        var found = new List<SeriesKey>();
        foreach (var typeName in _backend.ListFolders(RootFolder))
        {
            if (!MarketDataType.TryParse(typeName, out var type))
            {
                continue;
            }

            foreach (var sourceName in _backend.ListFolders($"{RootFolder}/{typeName}"))
            {
                if (!DataSource.IsValidName(sourceName))
                {
                    continue;
                }

                foreach (var instrumentName in _backend.ListFolders($"{RootFolder}/{typeName}/{sourceName}"))
                {
                    var series = TryReadSeries(type, sourceName, instrumentName);
                    if (series is not null && HasDayFiles(series.Value))
                    {
                        found.Add(series.Value);
                    }
                }
            }
        }

        return Task.FromResult<IReadOnlyList<SeriesKey>>(found);
    }

    private static SeriesKey? TryReadSeries(MarketDataType type, string sourceName, string instrumentName)
    {
        var isNumber = int.TryParse(instrumentName, NumberStyles.None, CultureInfo.InvariantCulture, out var instrumentValue);
        var instrument = new InstrumentId(instrumentValue);
        if (!isNumber || !instrument.IsAssigned || instrumentValue.ToString(CultureInfo.InvariantCulture) != instrumentName)
        {
            return null;
        }

        return new SeriesKey(instrument, type, new DataSource(sourceName));
    }

    private bool HasDayFiles(SeriesKey series)
    {
        var seriesFolder = SeriesFolder(series);
        foreach (var year in _backend.ListFolders(seriesFolder))
        {
            if (ListDayFiles($"{seriesFolder}/{year}").Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public Task<SeriesCoverage> GetCoverageAsync(SeriesKey series, CancellationToken cancellationToken)
    {
        var seriesFolder = SeriesFolder(series);
        var files = new List<StoredDayFile>();
        foreach (var year in _backend.ListFolders(seriesFolder))
        {
            files.AddRange(ListDayFiles($"{seriesFolder}/{year}"));
        }

        var versions = files
            .GroupBy(file => file.Name.Day)
            .SelectMany(day => CurrentVersions(day))
            .Select(file => file.Name.Describe());
        return Task.FromResult(new SeriesCoverage(series, versions));
    }

    private List<StoredDayFile> DayFilesOf(SeriesKey series, DateOnly day)
        => ListDayFiles(YearFolder(series, day)).Where(file => file.Name.Day == day).ToList();

    private List<StoredDayFile> ListDayFiles(string folder)
    {
        var files = new List<StoredDayFile>();
        foreach (var fileName in _backend.ListFiles(folder))
        {
            if (DayFileName.TryParse(fileName, out var name))
            {
                files.Add(new StoredDayFile(name!, $"{folder}/{fileName}"));
            }
        }

        return files;
    }

    /// <summary>
    /// The versions of a day that count, oldest first: every complete version, then the latest incomplete one if it is
    /// newer. Older incomplete files are leftovers of a replacement interrupted before its cleanup.
    /// </summary>
    private static List<StoredDayFile> CurrentVersions(IEnumerable<StoredDayFile> filesOfDay)
    {
        var ordered = filesOfDay.OrderBy(file => file.Name.KnownSince).ToList();
        var current = ordered.Where(file => file.Name.IsComplete).ToList();
        var latest = ordered.LastOrDefault();
        if (latest is not null && !latest.Name.IsComplete)
        {
            current.Add(latest);
        }

        return current;
    }

    private static string SeriesFolder(SeriesKey series)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{RootFolder}/{series.Type}/{series.Source.Name}/{series.Instrument.Value}");

    private static string YearFolder(SeriesKey series, DateOnly day)
        => string.Create(CultureInfo.InvariantCulture, $"{SeriesFolder(series)}/{day.Year:D4}");

    #endregion

    #region Writing versions

    /// <inheritdoc />
    public Task WriteDayAsync<TEvent>(HistoryDay<TEvent> day, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        ArgumentNullException.ThrowIfNull(day);
        var codec = DayFileCodecs.For<TEvent>();
        lock (_writeGate)
        {
            var filesOfDay = DayFilesOf(day.Series, day.Day);
            CheckFollows(day, CurrentVersions(filesOfDay).LastOrDefault());
            var name = new DayFileName(day.Day, day.Provenance.RetrievedAt, day.IsComplete, day.Events.Length);
            _backend.CreateAtomically($"{YearFolder(day.Series, day.Day)}/{name}", stream => codec.Write(stream, day));
            foreach (var replaced in filesOfDay.Where(file => !file.Name.IsComplete))
            {
                _backend.Delete(replaced.Path);
            }
        }

        return Task.CompletedTask;
    }

    private static void CheckFollows<TEvent>(HistoryDay<TEvent> day, StoredDayFile? latest)
        where TEvent : struct, IMarketDataEvent
    {
        if (latest is null)
        {
            return;
        }

        if (day.Provenance.RetrievedAt <= latest.Name.KnownSince)
        {
            throw new ArgumentException(
                $"{day.Series} on {day.Day} retrieved at {day.Provenance.RetrievedAt} is not newer than the version stored.",
                nameof(day));
        }

        if (latest.Name.IsComplete && !day.IsComplete)
        {
            throw new ArgumentException($"{day.Series} on {day.Day} is complete; an incomplete version cannot follow.", nameof(day));
        }
    }

    #endregion

    #region Reading versions

    /// <inheritdoc />
    public Task<HistoryDay<TEvent>?> ReadDayAsync<TEvent>(
        SeriesKey series,
        DateOnly day,
        Timestamp asOf,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var codec = DayFileCodecs.For<TEvent>();
        for (var attempt = 1; ; attempt++)
        {
            var version = CurrentVersions(DayFilesOf(series, day)).LastOrDefault(file => file.Name.KnownSince <= asOf);
            if (version is null)
            {
                return Task.FromResult<HistoryDay<TEvent>?>(null);
            }

            try
            {
                using var stream = _backend.OpenRead(version.Path);
                return Task.FromResult<HistoryDay<TEvent>?>(codec.Read(stream, series, day, version.Name.IsComplete));
            }
            catch (FileNotFoundException) when (attempt < ReadAttempts)
            {
                // An incomplete version was replaced between listing and opening: list again.
            }
        }
    }

    #endregion
}
