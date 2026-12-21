using Njord.Domain.Numerics;
using ParquetSharp;

namespace Njord.Storage.MarketData;

/// <summary>
/// Columns of the day files (docs/05-format-market-data.md §3, §6): their types, the writer settings, and reading and
/// writing them as raw integers, located by name so that files of other schema versions read too.
/// </summary>
internal static class ParquetColumns
{
    /// <summary>Rows in a row group: a reading by period skips the groups outside it.</summary>
    public const int RowGroupRows = 128_000;

    public static Column<int> InstrumentColumn(string name)
        => new(name);

    public static Column<long> TimestampColumn(string name)
        => new(name, LogicalType.Timestamp(isAdjustedToUtc: true, TimeUnit.Nanos));

    public static Column<long> PriceColumn(string name)
        => new(name, LogicalType.Decimal(18, Price.DecimalPlaces));

    public static Column<long?> OptionalPriceColumn(string name)
        => new(name, LogicalType.Decimal(18, Price.DecimalPlaces));

    public static Column<long> QuantityColumn(string name)
        => new(name, LogicalType.Decimal(18, Quantity.DecimalPlaces));

    /// <summary>Snappy, row groups of <see cref="RowGroupRows"/>, and the time columns delta-encoded.</summary>
    public static WriterProperties Properties(params string[] timeColumns)
    {
        var builder = new WriterPropertiesBuilder()
            .Compression(Compression.Snappy)
            .MaxRowGroupLength(RowGroupRows);
        foreach (var timeColumn in timeColumns)
        {
            builder.DisableDictionary(timeColumn).Encoding(timeColumn, Encoding.DeltaBinaryPacked);
        }

        return builder.Build();
    }

    #region Writing

    public static void WriteInts(RowGroupWriter rowGroup, ReadOnlySpan<int> values)
    {
        using var writer = (ColumnWriter<int>)rowGroup.NextColumn();
        writer.WriteBatch(values);
    }

    public static void WriteLongs(RowGroupWriter rowGroup, ReadOnlySpan<long> values)
    {
        using var writer = (ColumnWriter<long>)rowGroup.NextColumn();
        writer.WriteBatch(values);
    }

    /// <summary>Writes prices, an undefined price as null.</summary>
    public static void WriteOptionalPrices(RowGroupWriter rowGroup, ReadOnlySpan<Price> prices, long[] values, short[] levels)
    {
        var defined = 0;
        for (var index = 0; index < prices.Length; index++)
        {
            if (prices[index].IsDefined)
            {
                levels[index] = 1;
                values[defined] = prices[index].Raw;
                defined++;
            }
            else
            {
                levels[index] = 0;
            }
        }

        using var writer = (ColumnWriter<long>)rowGroup.NextColumn();
        writer.WriteBatch(prices.Length, levels.AsSpan(0, prices.Length), default, values.AsSpan(0, defined));
    }

    #endregion

    #region Reading

    /// <summary>The index of the column <paramref name="name"/>.</summary>
    /// <exception cref="InvalidDataException">The file has no such column.</exception>
    public static int IndexOf(ParquetFileReader file, string name)
    {
        var index = file.FileMetaData.Schema.ColumnIndex(name);
        if (index < 0)
        {
            throw new InvalidDataException($"The day file has no column '{name}'.");
        }

        return index;
    }

    /// <summary>Rows of the largest row group: the size of the buffers a reading needs.</summary>
    public static int LargestRowGroup(ParquetFileReader file)
    {
        var largest = 0L;
        for (var group = 0; group < file.FileMetaData.NumRowGroups; group++)
        {
            using var rowGroup = file.RowGroup(group);
            largest = Math.Max(largest, rowGroup.MetaData.NumRows);
        }

        return (int)largest;
    }

    public static void ReadInts(RowGroupReader rowGroup, int column, Span<int> values)
    {
        using var reader = (ColumnReader<int>)rowGroup.Column(column);
        var read = 0;
        while (read < values.Length)
        {
            read += (int)reader.ReadBatch(values.Length - read, values[read..], out _);
        }
    }

    public static void ReadLongs(RowGroupReader rowGroup, int column, Span<long> values)
    {
        using var reader = (ColumnReader<long>)rowGroup.Column(column);
        var read = 0;
        while (read < values.Length)
        {
            read += (int)reader.ReadBatch(values.Length - read, values[read..], out _);
        }
    }

    /// <summary>Reads prices, a null as <see cref="Price.Undefined"/>.</summary>
    public static void ReadOptionalPrices(RowGroupReader rowGroup, int column, Span<Price> prices, long[] values, short[] levels)
    {
        using var reader = (ColumnReader<long>)rowGroup.Column(column);
        var levelsRead = 0;
        var valuesRead = 0;
        while (levelsRead < prices.Length)
        {
            levelsRead += (int)reader.ReadBatch(
                prices.Length - levelsRead, levels.AsSpan(levelsRead), default, values.AsSpan(valuesRead), out var batchValues);
            valuesRead += (int)batchValues;
        }

        var nextValue = 0;
        for (var index = 0; index < prices.Length; index++)
        {
            if (levels[index] == 1)
            {
                prices[index] = new Price(values[nextValue]);
                nextValue++;
            }
            else
            {
                prices[index] = Price.Undefined;
            }
        }
    }

    #endregion
}
