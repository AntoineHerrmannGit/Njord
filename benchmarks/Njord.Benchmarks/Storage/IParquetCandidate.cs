using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Benchmarks.Storage;

/// <summary>
/// A .NET Parquet library, writing and reading day files in the schema of docs/05-format-market-data.md, version 1.
/// </summary>
internal interface IParquetCandidate
{
    string Name { get; }

    Task WriteTradesAsync(string path, Trade[] trades, ParquetSettings settings, IReadOnlyDictionary<string, string> metadata);

    Task<Trade[]> ReadTradesAsync(string path);

    /// <summary>
    /// The trades from <paramref name="from"/> included to <paramref name="until"/> excluded, skipping the row groups
    /// the statistics of the time column place outside.
    /// </summary>
    Task<Trade[]> ReadTradesWithinAsync(string path, Timestamp from, Timestamp until);

    Task WriteQuotesAsync(string path, Quote[] quotes, ParquetSettings settings, IReadOnlyDictionary<string, string> metadata);

    Task<Quote[]> ReadQuotesAsync(string path);

    Task<IReadOnlyDictionary<string, string>> ReadMetadataAsync(string path);
}
