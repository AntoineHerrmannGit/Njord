using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Tests.Fakes;

/// <summary>
/// A provider serving the days a test published, empty days otherwise; it records every call, and can be told to fail.
/// </summary>
internal sealed class FakeHistoricalDataProvider : IHistoricalDataProvider
{
    private readonly IClock _clock;
    private readonly Dictionary<DateOnly, object> _eventsByDay = [];

    public FakeHistoricalDataProvider(IClock clock, DataSource source, TimeSpanNs settlingDelay)
    {
        _clock = clock;
        Source = source;
        SettlingDelay = settlingDelay;
    }

    public DataSource Source { get; }

    public TimeSpanNs SettlingDelay { get; }

    /// <summary>The runs of days asked for, in order.</summary>
    public List<DayRange> Calls { get; } = [];

    /// <summary>When set, every call fails with it.</summary>
    public ProviderFailure? FailWith { get; set; }

    /// <summary>When true, every call returns one day less than asked for, as a broken connector would.</summary>
    public bool DropsLastDay { get; set; }

    /// <summary>Total number of days asked for.</summary>
    public int DaysFetched
        => Calls.Sum(call => call.Count);

    /// <summary>Makes <paramref name="events"/> the data of <paramref name="day"/>, replacing what was there.</summary>
    public void Publish<TEvent>(DateOnly day, params TEvent[] events)
        where TEvent : struct, IMarketDataEvent
        => _eventsByDay[day] = events;

    public Task<ProviderResponse<TEvent>> FetchAsync<TEvent>(
        SeriesKey series,
        DayRange days,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        Calls.Add(days);
        if (FailWith is not null)
        {
            return Task.FromResult(new ProviderResponse<TEvent>(FailWith));
        }

        var fetched = new List<FetchedDay<TEvent>>();
        foreach (var day in days.Days)
        {
            var events = _eventsByDay.TryGetValue(day, out var published) ? (TEvent[])published : [];
            fetched.Add(new FetchedDay<TEvent>(day, events));
        }

        if (DropsLastDay)
        {
            fetched.RemoveAt(fetched.Count - 1);
        }

        var provenance = new DataProvenance(Source, "fake/trades", _clock.Now, "1.0.0-test");
        return Task.FromResult(new ProviderResponse<TEvent>(provenance, fetched));
    }
}
