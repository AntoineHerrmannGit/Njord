namespace Njord.Platform.Secrets;

/// <summary>Settings of the secrets file, read from the section <c>Njord:Data</c> of the configuration.</summary>
public sealed class SecretsOptions
{
    /// <summary>The JSON file of the secrets, such as the API keys of data vendors; empty for <c>Njord/secrets.json</c> in the roaming folder of the user.</summary>
    public string? SecretsFile { get; set; }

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
