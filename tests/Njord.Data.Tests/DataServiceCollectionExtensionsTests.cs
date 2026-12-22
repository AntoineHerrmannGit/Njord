using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Composition;
using Njord.Data.Adjustment;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Data.Tests.Fakes;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;
using Njord.Reference.CorporateActions;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests;

public sealed class DataServiceCollectionExtensionsTests
{
    private static readonly DateOnly _monday = new(2026, 12, 14);

    [Fact]
    public async Task History_is_composed_from_the_providers_registered_and_the_codes_of_the_reference()
    {
        var clock = new ReplayClock(DayRange.StartOf(_monday));
        var provider = new FakeHistoricalDataProvider(clock, Polygon, TimeSpanNs.FromSeconds(3_600));
        var services = new ServiceCollection();
        services.AddSingleton<IMarketDataStore>(new InMemoryMarketDataStore());
        services.AddSingleton<IClock>(clock);
        services.AddSingleton<IHistoricalDataProvider>(provider);
        services.AddSingleton<IReferenceDataStore>(new InMemoryReferenceDataStore([Apple()]));
        services.AddSingleton<ICorporateActionStore>(new InMemoryCorporateActionStore());
        services.AddInstrumentReference();

        services.AddMarketDataHistory(new ConfigurationBuilder().Build());

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.NotNull(container.GetRequiredService<HistoricalDataService>());
        Assert.NotNull(container.GetRequiredService<AdjustedHistoryReader>());
        Assert.True(container.GetRequiredService<IServiceFactory<DataSource, IHistoricalDataProvider>>().TryGet(Polygon, out var found));
        Assert.Same(provider, found);
        var code = await container.GetRequiredService<IProviderCodes>().FindCodeAsync(new InstrumentId(1842), Polygon, _monday, TestContext.Current.CancellationToken);
        Assert.Equal(new ProviderCode("AAPL", NjordSymbolClass.Equity), code);
        Assert.IsType<NoMarketDataCache>(container.GetRequiredService<IMarketDataCache>());
    }

    private static InstrumentEntry Apple()
    {
        var since = ValidityPeriod.Since(DayRange.StartOf(new DateOnly(1980, 12, 12)));
        return new InstrumentEntry(new InstrumentId(1842), "Apple Inc.", [
            new IdentifierMapping(new InstrumentId(1842), NjordSymbol.Parse("EQ:AAPL.US").ToIdentifier(), since),
            new IdentifierMapping(new InstrumentId(1842), new InstrumentIdentifier(IdentifierScheme.ForSource(Polygon), "AAPL"), since)]);
    }
}
