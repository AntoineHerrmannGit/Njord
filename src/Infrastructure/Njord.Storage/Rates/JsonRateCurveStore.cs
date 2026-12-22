using System.Text.Json;
using System.Text.Json.Serialization;
using Njord.Data.Rates;
using Njord.Storage.Backends;

namespace Njord.Storage.Rates;

/// <summary>
/// The rate curves kept in JSON files under <c>rates/</c> in the data folder, one per curve, named after its identity
/// (<c>EUR.ALL.ECB.json</c>), by day. Read again each time, since the Host may have changed them. Each file is replaced
/// atomically.
/// </summary>
internal sealed class JsonRateCurveStore : IRateCurveStore
{
    private const string Folder = "rates";

    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    private readonly IStorageBackend _backend;

    public JsonRateCurveStore(IStorageBackend backend)
    {
        _backend = backend;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidDataException">The file is not valid JSON, or holds an invalid curve.</exception>
    public async Task<RateCurveHistory> LoadAsync(RateCurveId id, CancellationToken cancellationToken)
    {
        var name = FileNameOf(id);
        if (!_backend.ListFiles(Folder).Contains(name))
        {
            return RateCurveHistory.Empty(id);
        }

        var path = $"{Folder}/{name}";
        RateCurveFile? file;
        try
        {
            using var stream = _backend.OpenRead(path);
            file = await JsonSerializer.DeserializeAsync<RateCurveFile>(stream, _options, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{path} is not a valid file of rate curves: {exception.Message}", exception);
        }

        var versions = (file?.Curves ?? []).Select(record => RateCurveRecordMapper.ToVersion(record, path)).ToList();
        var checkedAt = file?.CheckedAt;
        return new RateCurveHistory(id, versions, checkedAt is null ? null : RateCurveRecordMapper.ToTimestamp(checkedAt.Value));
    }

    /// <inheritdoc />
    public Task SaveAsync(RateCurveHistory history, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(history);
        cancellationToken.ThrowIfCancellationRequested();
        var file = new RateCurveFile
        {
            CheckedAt = history.LastCheck?.ToDateTime(),
            Curves = history.Versions.Select(RateCurveRecordMapper.ToRecord).ToList(),
        };
        _backend.ReplaceAtomically($"{Folder}/{FileNameOf(history.Id)}", stream => JsonSerializer.Serialize(stream, file, _options));
        return Task.CompletedTask;
    }

    private static string FileNameOf(RateCurveId id)
        => $"{id}.json";
}
