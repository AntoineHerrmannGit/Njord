namespace Njord.Benchmarks.Storage;

/// <summary>Compression of the pages of a Parquet file, among those every Parquet reader supports.</summary>
internal enum ParquetCompression
{
    None,
    Snappy,
    Zstd,
}
