using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Njord.Backtest.Results;
using Njord.Data.History;
using Njord.Reference;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;
using Njord.Storage.Reference;
using Njord.Storage.Runs;

namespace Njord.Storage.Tests;

public sealed class StorageServiceCollectionExtensionsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public void Store_lives_in_the_folder_of_its_section_and_creates_nothing_when_built()
    {
        var dataFolder = Path.Combine(_folder.Path, "data");
        var services = new ServiceCollection();

        services.AddParquetMarketDataStore(Section(("Folder", dataFolder)));

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.IsType<ParquetMarketDataStore>(container.GetRequiredService<IMarketDataStore>());
        Assert.Equal(dataFolder, container.GetRequiredService<IOptions<MarketDataStoreOptions>>().Value.FolderOrDefault());
        Assert.False(Directory.Exists(dataFolder));
    }

    [Fact]
    public void Reference_shares_the_data_folder_of_the_market_data()
    {
        var dataFolder = Path.Combine(_folder.Path, "data");
        var services = new ServiceCollection();
        var section = Section(("Folder", dataFolder));

        services.AddParquetMarketDataStore(section).AddJsonReferenceDataStore(section);

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.IsType<JsonReferenceDataStore>(container.GetRequiredService<IReferenceDataStore>());
        Assert.Single(services, service => service.ServiceType == typeof(IStorageBackend));
        Assert.False(Directory.Exists(dataFolder));
    }

    [Fact]
    public void Backtests_are_kept_in_the_same_data_folder()
    {
        var dataFolder = Path.Combine(_folder.Path, "data");
        var services = new ServiceCollection();
        var section = Section(("Folder", dataFolder));

        services.AddParquetMarketDataStore(section).AddBacktestRunStore(section);

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.IsType<FolderBacktestRunStore>(container.GetRequiredService<IBacktestRunStore>());
        Assert.Single(services, service => service.ServiceType == typeof(IStorageBackend));
        Assert.False(Directory.Exists(dataFolder));
    }

    [Fact]
    public void Folder_left_out_is_the_local_data_folder_of_the_user()
    {
        var folder = new MarketDataStoreOptions().FolderOrDefault();

        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Njord", "data"), folder);
    }

    private static IConfiguration Section(params (string Key, string Value)[] values)
        => new ConfigurationBuilder().AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value))).Build();
}
