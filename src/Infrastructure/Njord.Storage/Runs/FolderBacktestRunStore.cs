using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Njord.Backtest.Results;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Storage.Backends;

namespace Njord.Storage.Runs;

/// <summary>
/// The backtests kept under <c>runs/&lt;id&gt;/</c> in the data folder: <c>equity.parquet</c>, <c>trades.json</c>,
/// <c>positions.json</c>, <c>journal.jsonl</c> (one line an event), <c>statistics.json</c>, and <c>manifest.json</c>,
/// written last: a folder without it is an unfinished run.
/// </summary>
internal sealed class FolderBacktestRunStore : IBacktestRunStore
{
    private const string Folder = "runs";
    private const string ManifestName = "manifest.json";

    private static readonly JsonSerializerOptions _lineOptions = CreateOptions(isIndented: false);
    private static readonly JsonSerializerOptions _fileOptions = CreateOptions(isIndented: true);

    private readonly IStorageBackend _backend;

    public FolderBacktestRunStore(IStorageBackend backend)
    {
        _backend = backend;
    }

    /// <inheritdoc />
    public bool Contains(string id)
        => _backend.ListFiles($"{Folder}/{id}").Count > 0;

    /// <inheritdoc />
    public Task SaveAsync(BacktestManifest manifest, BacktestResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(result);
        var run = $"{Folder}/{manifest.Id}";
        if (Contains(manifest.Id))
        {
            throw new IOException($"The backtest {manifest.Id} is already kept in {run}.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        _backend.CreateAtomically($"{run}/equity.parquet", stream => EquityFile.Write(stream, result.Equity));
        WriteJson($"{run}/trades.json", result.RoundTrips);
        WriteJson($"{run}/positions.json", result.FinalPositions);
        _backend.CreateAtomically($"{run}/journal.jsonl", stream => WriteJournal(stream, result.Journal));
        WriteJson($"{run}/statistics.json", result.Statistics);
        WriteJson($"{run}/{ManifestName}", manifest);
        return Task.CompletedTask;
    }

    private static void WriteJournal(Stream stream, IReadOnlyList<JournalEntry> journal)
    {
        foreach (var entry in journal)
        {
            JsonSerializer.Serialize(stream, entry, _lineOptions);
            stream.WriteByte((byte)'\n');
        }
    }

    private static JsonSerializerOptions CreateOptions(bool isIndented)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = isIndented,
            NewLine = "\n",
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new TextConverter<Timestamp>(time => time.ToDateTime().ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture)));
        options.Converters.Add(new TextConverter<TimeSpanNs>(duration => duration.ToString()));
        options.Converters.Add(new TextConverter<InstrumentId>(instrument => instrument.ToString()));
        options.Converters.Add(new TextConverter<SeriesKey>(series => series.ToString()));
        options.Converters.Add(new TextConverter<Currency>(currency => currency.ToString()));
        options.Converters.Add(new TextConverter<Money>(money => money.ToString()));
        options.Converters.Add(new TextConverter<Quantity>(quantity => quantity.ToString()));
        options.Converters.Add(new TextConverter<Price>(price => price.IsDefined ? price.ToString() : null));
        return options;
    }

    private void WriteJson<TContent>(string path, TContent content)
        => _backend.CreateAtomically(path, stream => JsonSerializer.Serialize(stream, content, _fileOptions));
}
