using System.Text.Json;
using Njord.Reference;
using Njord.Storage.Backends;

namespace Njord.Storage.Reference;

/// <summary>
/// The reference kept in JSON files under <c>reference/</c> in the data folder, one per class of Njord symbol
/// (<c>index.json</c>, <c>equity.json</c>…), indented and in a stable order so that they can be read, edited by hand
/// and compared. Each file is replaced atomically; a file left empty is deleted.
/// </summary>
internal sealed class JsonReferenceDataStore : IReferenceDataStore
{
    private const string Folder = "reference";

    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    private readonly IStorageBackend _backend;

    public JsonReferenceDataStore(IStorageBackend backend)
    {
        _backend = backend;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidDataException">A file is not valid JSON, or holds an invalid instrument.</exception>
    public async Task<IReadOnlyList<InstrumentEntry>> LoadAsync(CancellationToken cancellationToken)
    {
        var present = _backend.ListFiles(Folder);
        var entries = new List<InstrumentEntry>();
        foreach (var name in ReferenceFileName.All.Where(present.Contains))
        {
            var path = $"{Folder}/{name}";
            ReferenceFile? file;
            try
            {
                using var stream = _backend.OpenRead(path);
                file = await JsonSerializer.DeserializeAsync<ReferenceFile>(stream, _options, cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"{path} is not a valid reference file: {exception.Message}", exception);
            }

            foreach (var record in file?.Instruments ?? [])
            {
                entries.Add(ReferenceRecordMapper.ToEntry(record, path));
            }
        }

        return entries;
    }

    /// <inheritdoc />
    public Task SaveAsync(IReadOnlyList<InstrumentEntry> entries, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);
        foreach (var name in ReferenceFileName.All)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var records = entries
                .Where(entry => ReferenceFileName.Of(entry.LatestSymbol.Class) == name)
                .OrderBy(entry => entry.Id.Value)
                .Select(ReferenceRecordMapper.ToRecord)
                .ToList();
            var path = $"{Folder}/{name}";
            if (records.Count == 0)
            {
                _backend.Delete(path);
            }
            else
            {
                var file = new ReferenceFile { Instruments = records };
                _backend.ReplaceAtomically(path, stream => JsonSerializer.Serialize(stream, file, _options));
            }
        }

        return Task.CompletedTask;
    }
}
