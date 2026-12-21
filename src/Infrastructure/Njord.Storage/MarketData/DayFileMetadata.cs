using System.Globalization;
using Njord.Data.History;
using Njord.Domain.MarketData;

namespace Njord.Storage.MarketData;

/// <summary>The key-value metadata of a day file (docs/05-format-market-data.md §4), written and read back.</summary>
internal static class DayFileMetadata
{
    public const int SchemaVersion = 1;

    private const string SchemaVersionKey = "njord.schema_version";
    private const string SourceKey = "njord.source";
    private const string DatasetKey = "njord.provenance.dataset";
    private const string RetrievedAtKey = "njord.provenance.retrieved_at";
    private const string ConnectorVersionKey = "njord.provenance.connector_version";

    public static Dictionary<string, string> Of<TEvent>(HistoryDay<TEvent> day)
        where TEvent : struct, IMarketDataEvent
    {
        var metadata = new Dictionary<string, string>
        {
            [SchemaVersionKey] = SchemaVersion.ToString(CultureInfo.InvariantCulture),
            ["njord.series"] = day.Series.ToString(),
            ["njord.instrument_id"] = day.Series.Instrument.Value.ToString(CultureInfo.InvariantCulture),
            ["njord.data_type"] = day.Series.Type.ToString(),
            [SourceKey] = day.Series.Source.Name,
            ["njord.day"] = day.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["njord.complete"] = day.IsComplete ? "true" : "false",
            [DatasetKey] = day.Provenance.Dataset,
            [RetrievedAtKey] = TimestampText.FormatIso(day.Provenance.RetrievedAt),
            [ConnectorVersionKey] = day.Provenance.ConnectorVersion,
        };
        if (day.Series.Type.BarPeriod is not null)
        {
            metadata["njord.bar_period"] = day.Series.Type.BarPeriod.Value.ToString();
        }

        return metadata;
    }

    /// <summary>The provenance written in the file.</summary>
    /// <exception cref="InvalidDataException">The metadata lacks or garbles the provenance.</exception>
    public static DataProvenance ReadProvenance(IReadOnlyDictionary<string, string> metadata)
    {
        if (!metadata.TryGetValue(SourceKey, out var source)
            || !metadata.TryGetValue(DatasetKey, out var dataset)
            || !metadata.TryGetValue(RetrievedAtKey, out var retrievedAtText)
            || !metadata.TryGetValue(ConnectorVersionKey, out var connectorVersion)
            || !TimestampText.TryParseIso(retrievedAtText, out var retrievedAt))
        {
            throw new InvalidDataException("The day file lacks its provenance.");
        }

        return new DataProvenance(new DataSource(source), dataset, retrievedAt, connectorVersion);
    }
}
