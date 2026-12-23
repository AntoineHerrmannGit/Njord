using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Strategies.Library;

namespace Njord.Storage.Tests.Strategies;

public sealed class FolderStrategyFilesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public void Files_are_listed_and_read_by_their_path_in_the_library()
    {
        Directory.CreateDirectory(Path.Combine(_folder.Path, "strategies", "Trend"));
        File.WriteAllText(Path.Combine(_folder.Path, "strategies", "Trend", "Trend.cs"), "class Trend;");
        var files = FilesOf(("Folder", _folder.Path));

        Assert.Equal(["Trend"], files.ListFolders(""));
        Assert.Equal(["Trend.cs"], files.ListFiles("Trend"));
        using var reader = new StreamReader(files.OpenRead("Trend/Trend.cs"));
        Assert.Equal("class Trend;", reader.ReadToEnd());
    }

    [Fact]
    public void Folder_can_be_elsewhere_than_in_the_data()
    {
        var elsewhere = Path.Combine(_folder.Path, "my-repository");

        var files = FilesOf(("Folder", _folder.Path), ("StrategiesFolder", elsewhere));

        Assert.Equal(elsewhere, files.Location);
        Assert.Empty(files.ListFolders(""));
        Assert.False(Directory.Exists(elsewhere));
    }

    private static IStrategyFiles FilesOf(params (string Key, string Value)[] settings)
    {
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(setting => new KeyValuePair<string, string?>(setting.Key, setting.Value)))
            .Build();
        using var services = new ServiceCollection().AddStrategyFiles(section).BuildServiceProvider();
        return services.GetRequiredService<IStrategyFiles>();
    }
}
