using Njord.Composition;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.Sources;

/// <summary>
/// A source of historical market data, such as a data vendor (DATA-02): one connector per provider. Every call may
/// cost money, so the history never asks twice for a complete day. Providers are told apart by their source, through
/// an <see cref="IServiceFactory{TKey, TService}"/>.
/// </summary>
public interface IHistoricalDataProvider : IKeyedService<DataSource>
{
    /// <summary>The source the data comes from; series of this source are fetched from this provider.</summary>
    DataSource Source { get; }

    /// <summary>A provider is the one of its source.</summary>
    DataSource IKeyedService<DataSource>.Key
        => Source;

    /// <summary>
    /// How long after the end of a UTC day the provider still adds to it or corrects it. Until then the day is kept
    /// as incomplete and fetched again when asked for.
    /// </summary>
    TimeSpanNs SettlingDelay { get; }

    /// <summary>
    /// Fetches every day of <paramref name="days"/> for <paramref name="series"/>, empty days included; or says why
    /// it cannot.
    /// </summary>
    Task<ProviderResponse<TEvent>> FetchAsync<TEvent>(
        SeriesKey series,
        DayRange days,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent;
}
