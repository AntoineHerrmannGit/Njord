namespace Njord.Host;

/// <summary>Settings of the market data history, section <c>Njord:Data</c> of the configuration.</summary>
public sealed class DataOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string Section = "Njord:Data";

    /// <summary>Folder of the store; empty for the local data folder of the user, under <c>Njord/data</c>.</summary>
    public string? Folder { get; set; }

    /// <summary>The JSON file of the secrets, such as the API keys of data vendors; empty for <c>Njord/secrets.json</c> in the roaming folder of the user.</summary>
    public string? SecretsFile { get; set; }

    /// <summary>The code of each instrument at each source, until the instrument reference exists.</summary>
    public List<ProviderCodeOptions> ProviderCodes { get; set; } = [];

    /// <summary>The folder of the store, the default filled in.</summary>
    public string FolderOrDefault()
    {
        if (!string.IsNullOrWhiteSpace(Folder))
        {
            return Folder;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Njord", "data");
    }

    /// <summary>The secrets file, the default filled in.</summary>
    public string SecretsFileOrDefault()
    {
        if (!string.IsNullOrWhiteSpace(SecretsFile))
        {
            return SecretsFile;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Njord", "secrets.json");
    }
}
