using Microsoft.Extensions.DependencyInjection;
using Njord.Backtest.Preparation;
using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference.CorporateActions;

namespace Njord.Backtest.Tests;

public sealed class BacktestServiceCollectionExtensionsTests
{
    [Fact]
    public void Preparation_is_built_from_the_stores_of_the_process()
    {
        var store = new InMemoryMarketDataStore();
        var providers = new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([]);
        var services = new ServiceCollection();
        services.AddSingleton<IMarketDataStore>(store);
        services.AddSingleton<ICorporateActionStore>(new InMemoryCorporateActionStore());
        services.AddSingleton(new HistoricalDataService(store, providers, new NoMarketDataCache(), new ReplayClock(Timestamp.UnixEpoch)));

        services.AddBacktest();

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.NotNull(container.GetRequiredService<BacktestPreparation>());
    }
}
