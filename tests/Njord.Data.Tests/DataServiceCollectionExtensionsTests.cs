using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Data.Tests.Fakes;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests;

public sealed class DataServiceCollectionExtensionsTests
{
    private static readonly DateOnly _monday = new(2026, 12, 14);

    [Fact]
    public void History_is_composed_from_the_providers_registered_and_the_code_table_of_its_section()
    {
        var clock = new ReplayClock(DayRange.StartOf(_monday));
        var provider = new FakeHistoricalDataProvider(clock, Polygon, TimeSpanNs.FromSeconds(3_600));
        var services = new ServiceCollection();
        services.AddSingleton<IMarketDataStore>(new InMemoryMarketDataStore());
        services.AddSingleton<IClock>(clock);
        services.AddSingleton<IHistoricalDataProvider>(provider);

        services.AddMarketDataHistory(Section(
            ("ProviderCodes:0:Source", "POLYGON"),
            ("ProviderCodes:0:Instrument", "1842"),
            ("ProviderCodes:0:Code", "AAPL")));

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.NotNull(container.GetRequiredService<HistoricalDataService>());
        Assert.True(container.GetRequiredService<IServiceFactory<DataSource, IHistoricalDataProvider>>().TryGet(Polygon, out var found));
        Assert.Same(provider, found);
        Assert.Equal("AAPL", container.GetRequiredService<IProviderCodes>().FindCode(new InstrumentId(1842), Polygon, _monday));
        Assert.IsType<NoMarketDataCache>(container.GetRequiredService<IMarketDataCache>());
    }

    private static IConfiguration Section(params (string Key, string Value)[] values)
        => new ConfigurationBuilder().AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value))).Build();
}
