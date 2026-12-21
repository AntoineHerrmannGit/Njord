using System.Text.Json;
using Njord.Security.Secrets;

namespace Njord.Platform.Secrets;

/// <summary>
/// Secrets read from a JSON file of the user, outside the repository, such as
/// <c>{ "massive.api_key": "..." }</c>. The file is read at each request, so a key changed in it is taken at once; a
/// missing file means no secret.
/// </summary>
public sealed class FileSecretProvider : ISecretProvider
{
    private readonly string _path;

    /// <summary>Reads the secrets of the file <paramref name="path"/>.</summary>
    public FileSecretProvider(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidDataException">The file is not a JSON object of strings.</exception>
    public async Task<string?> FindSecretAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!File.Exists(_path))
        {
            return null;
        }

        await using var file = File.OpenRead(_path);
        Dictionary<string, string>? secrets;
        try
        {
            secrets = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(file, cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The secrets file {_path} is not a JSON object of strings.", exception);
        }

        if (secrets is null || !secrets.TryGetValue(name, out var secret) || string.IsNullOrWhiteSpace(secret))
        {
            return null;
        }

        return secret;
    }
}
