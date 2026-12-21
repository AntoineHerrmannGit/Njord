using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.History;

/// <summary>
/// The local history of market data (DATA-04, DATA-07): days of series, kept in versions, without purge. Described
/// in business terms only, so files, a database or memory can implement it; every implementation passes the same
/// contract tests.
/// </summary>
/// <remarks>
/// Versions of a day follow three rules. A day not stored yet gets its first version. A day whose latest version is
/// incomplete has it replaced: an incomplete day keeps no history. A day whose latest version is complete gets a new
/// complete version on top, and keeps the old one for readings as of an earlier time.
/// </remarks>
public interface IMarketDataStore
{
    /// <summary>Every series the store holds at least one day of, in no particular order.</summary>
    Task<IReadOnlyList<SeriesKey>> ListSeriesAsync(CancellationToken cancellationToken);

    /// <summary>The days of <paramref name="series"/> the store holds, with every version of each.</summary>
    Task<SeriesCoverage> GetCoverageAsync(SeriesKey series, CancellationToken cancellationToken);

    /// <summary>Stores a version of a day, following the rules of versions.</summary>
    /// <exception cref="ArgumentException">
    /// The day is incomplete while its latest version is complete, or it was not retrieved after the latest version.
    /// </exception>
    Task WriteDayAsync<TEvent>(HistoryDay<TEvent> day, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent;

    /// <summary>
    /// The version of <paramref name="day"/> that was the latest at <paramref name="asOf"/>, or null when the day was
    /// not known yet.
    /// </summary>
    Task<HistoryDay<TEvent>?> ReadDayAsync<TEvent>(
        SeriesKey series,
        DateOnly day,
        Timestamp asOf,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent;
}
