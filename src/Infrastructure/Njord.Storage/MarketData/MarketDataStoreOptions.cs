namespace Njord.Storage.MarketData;

/// <summary>Settings of the market data store, read from the section <c>Njord:Data</c> of the configuration.</summary>
public sealed class MarketDataStoreOptions
{
    /// <summary>Folder of the store; empty for the local data folder of the user, under <c>Njord/data</c>.</summary>
    public string? Folder { get; set; }

    /// <summary>The folder of the store, the default filled in.</summary>
    public string FolderOrDefault()
    {
        if (!string.IsNullOrWhiteSpace(Folder))
        {
            return Folder;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Njord", "data");
    }
}
