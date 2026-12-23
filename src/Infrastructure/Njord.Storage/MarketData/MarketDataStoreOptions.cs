namespace Njord.Storage.MarketData;

/// <summary>Settings of the data folder, shared by the stores, read from the section <c>Njord:Data</c> of the configuration.</summary>
public sealed class MarketDataStoreOptions
{
    /// <summary>The data folder; empty for the local data folder of the user, under <c>Njord/data</c>.</summary>
    public string? Folder { get; set; }

    /// <summary>The folder of the strategies, often a repository of its own; empty for <c>strategies</c> in the data folder.</summary>
    public string? StrategiesFolder { get; set; }

    /// <summary>The data folder, the default filled in.</summary>
    public string FolderOrDefault()
    {
        if (!string.IsNullOrWhiteSpace(Folder))
        {
            return Folder;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Njord", "data");
    }

    /// <summary>The folder of the strategies, the default filled in.</summary>
    public string StrategiesFolderOrDefault()
        => string.IsNullOrWhiteSpace(StrategiesFolder) ? Path.Combine(FolderOrDefault(), "strategies") : StrategiesFolder;
}
