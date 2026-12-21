using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Njord.Data.History;
using Njord.Storage.MarketData;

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
    public void Folder_left_out_is_the_local_data_folder_of_the_user()
    {
        var folder = new MarketDataStoreOptions().FolderOrDefault();

        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Njord", "data"), folder);
    }

    private static IConfiguration Section(params (string Key, string Value)[] values)
        => new ConfigurationBuilder().AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value))).Build();
}
