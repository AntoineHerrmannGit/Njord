using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// A data vendor that bills each day it serves: it serves the trades a test published, and can correct them.
/// </summary>
internal sealed class PayingProvider : IHistoricalDataProvider
{
    private readonly IClock _clock;
    private readonly Dictionary<DateOnly, Trade[]> _tradesByDay = [];

    public PayingProvider(IClock clock, DataSource source)
    {
        _clock = clock;
        Source = source;
    }

    public DataSource Source { get; }

    public TimeSpanNs SettlingDelay
        => TimeSpanNs.FromSeconds(2 * 3_600);

    /// <summary>Number of days billed so far.</summary>
    public int BilledDays { get; private set; }

    /// <summary>When true, the vendor refuses every call.</summary>
    public bool IsDown { get; set; }

    public void Publish(DateOnly day, Trade[] trades)
        => _tradesByDay[day] = trades;

    public Task<ProviderResponse<TEvent>> FetchAsync<TEvent>(
        SeriesKey series,
        DayRange days,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        if (IsDown)
        {
            var failure = new ProviderFailure(ProviderFailureReason.Unavailable, "The vendor does not answer.");
            return Task.FromResult(new ProviderResponse<TEvent>(failure));
        }

        BilledDays += days.Count;
        var fetched = new List<FetchedDay<TEvent>>();
        foreach (var day in days.Days)
        {
            Trade[] trades = [];
            if (_tradesByDay.TryGetValue(day, out var published))
            {
                trades = published;
            }

            fetched.Add(new FetchedDay<TEvent>(day, (TEvent[])(object)trades));
        }

        var provenance = new DataProvenance(Source, "stocks/trades", _clock.Now, "1.0.0");
        return Task.FromResult(new ProviderResponse<TEvent>(provenance, fetched));
    }
}
