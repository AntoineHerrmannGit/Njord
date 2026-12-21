namespace Njord.Benchmarks.Storage;

/// <summary>How a day file is written: its compression, and the number of rows in each row group.</summary>
internal sealed record ParquetSettings(ParquetCompression Compression, int RowGroupRows)
{
    public override string ToString()
        => $"{Compression}, {RowGroupRows:N0} rows";
}
