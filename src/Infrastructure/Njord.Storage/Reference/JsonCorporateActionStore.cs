using System.Text.Json;
using System.Text.Json.Serialization;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Reference.CorporateActions;
using Njord.Storage.Backends;

namespace Njord.Storage.Reference;

/// <summary>
/// The corporate actions kept in JSON files under <c>reference/corporate-actions/</c> in the data folder, one per
/// instrument, named after its identity (<c>1842.json</c>), by ex-date, so that they can be read and completed by hand.
/// Read again each time, since the Host may have changed them. Each file is replaced atomically.
/// </summary>
internal sealed class JsonCorporateActionStore : ICorporateActionStore
{
    private const string Folder = "reference/corporate-actions";

    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    private readonly IStorageBackend _backend;

    public JsonCorporateActionStore(IStorageBackend backend)
    {
        _backend = backend;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidDataException">The file is not valid JSON, or holds an invalid action.</exception>
    public async Task<CorporateActionBook> LoadAsync(InstrumentId instrument, CancellationToken cancellationToken)
    {
        var name = FileNameOf(instrument);
        if (!_backend.ListFiles(Folder).Contains(name))
        {
            return CorporateActionBook.Empty(instrument);
        }

        var path = $"{Folder}/{name}";
        CorporateActionFile? file;
        try
        {
            using var stream = _backend.OpenRead(path);
            file = await JsonSerializer.DeserializeAsync<CorporateActionFile>(stream, _options, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{path} is not a valid file of corporate actions: {exception.Message}", exception);
        }

        var entries = (file?.Actions ?? []).Select(record => CorporateActionRecordMapper.ToEntry(instrument, record, path)).ToList();
        var checks = (file?.Checks ?? []).Select(record => ToCheck(record, path)).ToList();
        return new CorporateActionBook(instrument, entries, checks);
    }

    /// <inheritdoc />
    public Task SaveAsync(CorporateActionBook book, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(book);
        cancellationToken.ThrowIfCancellationRequested();
        var file = new CorporateActionFile
        {
            Checks = book.Checks
                .OrderBy(check => check.Source.Name, StringComparer.Ordinal)
                .Select(check => new CorporateActionCheckRecord { Source = check.Source.Name, At = check.At.ToDateTime() })
                .ToList(),
            Actions = book.Entries
                .OrderBy(entry => entry.Action.ExDate)
                .ThenBy(entry => entry.Action.RecordedAt)
                .Select(CorporateActionRecordMapper.ToRecord)
                .ToList(),
        };
        _backend.ReplaceAtomically($"{Folder}/{FileNameOf(book.Instrument)}", stream => JsonSerializer.Serialize(stream, file, _options));
        return Task.CompletedTask;
    }

    private static string FileNameOf(InstrumentId instrument)
        => $"{instrument.Value}.json";

    private static CorporateActionCheck ToCheck(CorporateActionCheckRecord record, string path)
    {
        if (record.Source is null || !DataSource.IsValidName(record.Source))
        {
            throw new InvalidDataException($"{path}: '{record.Source}' is not the name of a source.");
        }

        return new CorporateActionCheck(new DataSource(record.Source), CorporateActionRecordMapper.ToTimestamp(record.At));
    }
}
