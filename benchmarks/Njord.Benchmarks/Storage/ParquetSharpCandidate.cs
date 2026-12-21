using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using ParquetSharp;

namespace Njord.Benchmarks.Storage;

/// <summary>
/// ParquetSharp, over Apache Arrow C++: columns are written and read as raw 64-bit integers, the values of
/// <see cref="Timestamp"/>, <see cref="Price"/> and <see cref="Quantity"/>, under their logical types. Timestamps,
/// increasing, are delta-encoded; the other columns keep the default encoding (dictionary).
/// </summary>
internal sealed class ParquetSharpCandidate : IParquetCandidate
{
    private const int InstrumentColumn = 0;
    private const int ExchangeTimeColumn = 1;

    public string Name
        => "ParquetSharp";

    #region Trades

    public Task WriteTradesAsync(string path, Trade[] trades, ParquetSettings settings, IReadOnlyDictionary<string, string> metadata)
    {
        Column[] columns =
        [
            new Column<int>("instrument_id"),
            TimestampColumn("exchange_time"),
            TimestampColumn("receive_time"),
            PriceColumn("price"),
            QuantityColumn("size"),
        ];
        using var properties = Properties(settings);
        using var file = new ParquetFileWriter(path, columns, properties, metadata);
        var instruments = new int[settings.RowGroupRows];
        var values = new long[settings.RowGroupRows];
        for (var start = 0; start < trades.Length; start += settings.RowGroupRows)
        {
            var rows = trades.AsSpan(start, Math.Min(settings.RowGroupRows, trades.Length - start));
            using var rowGroup = file.AppendRowGroup();
            for (var index = 0; index < rows.Length; index++)
            {
                instruments[index] = rows[index].Instrument.Value;
            }

            WriteInts(rowGroup, instruments.AsSpan(0, rows.Length));
            WriteLongs(rowGroup, rows, values, trade => trade.ExchangeTime.Nanoseconds);
            WriteLongs(rowGroup, rows, values, trade => trade.ReceiveTime.Nanoseconds);
            WriteLongs(rowGroup, rows, values, trade => trade.Price.Raw);
            WriteLongs(rowGroup, rows, values, trade => trade.Size.Raw);
        }

        file.Close();
        return Task.CompletedTask;
    }

    public Task<Trade[]> ReadTradesAsync(string path)
        => ReadTradesWithinAsync(path, Timestamp.MinValue, Timestamp.MaxValue);

    public Task<Trade[]> ReadTradesWithinAsync(string path, Timestamp from, Timestamp until)
    {
        using var file = new ParquetFileReader(path);
        var trades = new List<Trade>();
        for (var group = 0; group < file.FileMetaData.NumRowGroups; group++)
        {
            using var rowGroup = file.RowGroup(group);
            if (!MayHoldTimes(rowGroup, from, until))
            {
                continue;
            }

            var rows = (int)rowGroup.MetaData.NumRows;
            var instruments = ReadInts(rowGroup, InstrumentColumn, rows);
            var exchangeTimes = ReadLongs(rowGroup, ExchangeTimeColumn, rows);
            var receiveTimes = ReadLongs(rowGroup, 2, rows);
            var prices = ReadLongs(rowGroup, 3, rows);
            var sizes = ReadLongs(rowGroup, 4, rows);
            for (var index = 0; index < rows; index++)
            {
                var time = new Timestamp(exchangeTimes[index]);
                if (time >= from && time < until)
                {
                    trades.Add(new Trade(
                        new InstrumentId(instruments[index]), time, new Timestamp(receiveTimes[index]), new Price(prices[index]), new Quantity(sizes[index])));
                }
            }
        }

        return Task.FromResult(trades.ToArray());
    }

    #endregion

    #region Quotes

    public Task WriteQuotesAsync(string path, Quote[] quotes, ParquetSettings settings, IReadOnlyDictionary<string, string> metadata)
    {
        Column[] columns =
        [
            new Column<int>("instrument_id"),
            TimestampColumn("exchange_time"),
            TimestampColumn("receive_time"),
            new Column<long?>("bid", LogicalType.Decimal(18, Price.DecimalPlaces)),
            QuantityColumn("bid_size"),
            new Column<long?>("ask", LogicalType.Decimal(18, Price.DecimalPlaces)),
            QuantityColumn("ask_size"),
        ];
        using var properties = Properties(settings);
        using var file = new ParquetFileWriter(path, columns, properties, metadata);
        var instruments = new int[settings.RowGroupRows];
        var values = new long[settings.RowGroupRows];
        var levels = new short[settings.RowGroupRows];
        for (var start = 0; start < quotes.Length; start += settings.RowGroupRows)
        {
            var rows = quotes.AsSpan(start, Math.Min(settings.RowGroupRows, quotes.Length - start));
            using var rowGroup = file.AppendRowGroup();
            for (var index = 0; index < rows.Length; index++)
            {
                instruments[index] = rows[index].Instrument.Value;
            }

            WriteInts(rowGroup, instruments.AsSpan(0, rows.Length));
            WriteLongs(rowGroup, rows, values, quote => quote.ExchangeTime.Nanoseconds);
            WriteLongs(rowGroup, rows, values, quote => quote.ReceiveTime.Nanoseconds);
            WritePrices(rowGroup, rows, values, levels, quote => quote.Bid);
            WriteLongs(rowGroup, rows, values, quote => quote.BidSize.Raw);
            WritePrices(rowGroup, rows, values, levels, quote => quote.Ask);
            WriteLongs(rowGroup, rows, values, quote => quote.AskSize.Raw);
        }

        file.Close();
        return Task.CompletedTask;
    }

    public Task<Quote[]> ReadQuotesAsync(string path)
    {
        using var file = new ParquetFileReader(path);
        var quotes = new Quote[file.FileMetaData.NumRows];
        var next = 0;
        for (var group = 0; group < file.FileMetaData.NumRowGroups; group++)
        {
            using var rowGroup = file.RowGroup(group);
            var rows = (int)rowGroup.MetaData.NumRows;
            var instruments = ReadInts(rowGroup, InstrumentColumn, rows);
            var exchangeTimes = ReadLongs(rowGroup, ExchangeTimeColumn, rows);
            var receiveTimes = ReadLongs(rowGroup, 2, rows);
            var bids = ReadPrices(rowGroup, 3, rows);
            var bidSizes = ReadLongs(rowGroup, 4, rows);
            var asks = ReadPrices(rowGroup, 5, rows);
            var askSizes = ReadLongs(rowGroup, 6, rows);
            for (var index = 0; index < rows; index++)
            {
                quotes[next++] = new Quote(
                    new InstrumentId(instruments[index]),
                    new Timestamp(exchangeTimes[index]),
                    new Timestamp(receiveTimes[index]),
                    bids[index],
                    new Quantity(bidSizes[index]),
                    asks[index],
                    new Quantity(askSizes[index]));
            }
        }

        return Task.FromResult(quotes);
    }

    #endregion

    #region Columns

    public Task<IReadOnlyDictionary<string, string>> ReadMetadataAsync(string path)
    {
        using var file = new ParquetFileReader(path);
        IReadOnlyDictionary<string, string> metadata = new Dictionary<string, string>(file.FileMetaData.KeyValueMetadata);
        return Task.FromResult(metadata);
    }

    private static Column<long> TimestampColumn(string name)
        => new Column<long>(name, LogicalType.Timestamp(isAdjustedToUtc: true, TimeUnit.Nanos));

    private static Column<long> PriceColumn(string name)
        => new Column<long>(name, LogicalType.Decimal(18, Price.DecimalPlaces));

    private static Column<long> QuantityColumn(string name)
        => new Column<long>(name, LogicalType.Decimal(18, Quantity.DecimalPlaces));

    private static WriterProperties Properties(ParquetSettings settings)
    {
        var compression = settings.Compression switch
        {
            ParquetCompression.None => Compression.Uncompressed,
            ParquetCompression.Snappy => Compression.Snappy,
            _ => Compression.Zstd,
        };
        var builder = new WriterPropertiesBuilder()
            .Compression(compression)
            .MaxRowGroupLength(settings.RowGroupRows);
        if (compression == Compression.Zstd)
        {
            builder.CompressionLevel(1);
        }

        foreach (var timeColumn in new[] { "exchange_time", "receive_time" })
        {
            builder.DisableDictionary(timeColumn).Encoding(timeColumn, Encoding.DeltaBinaryPacked);
        }

        return builder.Build();
    }

    private static void WriteInts(RowGroupWriter rowGroup, ReadOnlySpan<int> values)
    {
        using var writer = (ColumnWriter<int>)rowGroup.NextColumn();
        writer.WriteBatch(values);
    }

    private static void WriteLongs<TRow>(RowGroupWriter rowGroup, ReadOnlySpan<TRow> rows, long[] values, Func<TRow, long> select)
    {
        for (var index = 0; index < rows.Length; index++)
        {
            values[index] = select(rows[index]);
        }

        using var writer = (ColumnWriter<long>)rowGroup.NextColumn();
        writer.WriteBatch(values.AsSpan(0, rows.Length));
    }

    private static void WritePrices<TRow>(RowGroupWriter rowGroup, ReadOnlySpan<TRow> rows, long[] values, short[] levels, Func<TRow, Price> select)
    {
        var defined = 0;
        for (var index = 0; index < rows.Length; index++)
        {
            var price = select(rows[index]);
            if (price.IsDefined)
            {
                levels[index] = 1;
                values[defined++] = price.Raw;
            }
            else
            {
                levels[index] = 0;
            }
        }

        using var writer = (ColumnWriter<long>)rowGroup.NextColumn();
        writer.WriteBatch(rows.Length, levels.AsSpan(0, rows.Length), default, values.AsSpan(0, defined));
    }

    private static int[] ReadInts(RowGroupReader rowGroup, int column, int rows)
    {
        var values = new int[rows];
        using var reader = (ColumnReader<int>)rowGroup.Column(column);
        var read = 0;
        while (read < rows)
        {
            read += (int)reader.ReadBatch(rows - read, values.AsSpan(read), out _);
        }

        return values;
    }

    private static long[] ReadLongs(RowGroupReader rowGroup, int column, int rows)
    {
        var values = new long[rows];
        using var reader = (ColumnReader<long>)rowGroup.Column(column);
        var read = 0;
        while (read < rows)
        {
            read += (int)reader.ReadBatch(rows - read, values.AsSpan(read), out _);
        }

        return values;
    }

    private static Price[] ReadPrices(RowGroupReader rowGroup, int column, int rows)
    {
        var values = new long[rows];
        var levels = new short[rows];
        using var reader = (ColumnReader<long>)rowGroup.Column(column);
        var levelsRead = 0;
        var valuesRead = 0;
        while (levelsRead < rows)
        {
            levelsRead += (int)reader.ReadBatch(rows - levelsRead, levels.AsSpan(levelsRead), default, values.AsSpan(valuesRead), out var batchValues);
            valuesRead += (int)batchValues;
        }

        var prices = new Price[rows];
        var nextValue = 0;
        for (var index = 0; index < rows; index++)
        {
            prices[index] = levels[index] == 1 ? new Price(values[nextValue++]) : Price.Undefined;
        }

        return prices;
    }

    private static bool MayHoldTimes(RowGroupReader rowGroup, Timestamp from, Timestamp until)
    {
        using var chunk = rowGroup.MetaData.GetColumnChunkMetaData(ExchangeTimeColumn);
        if (chunk.Statistics is not Statistics<long> statistics || !statistics.HasMinMax)
        {
            return true;
        }

        return statistics.Max >= from.Nanoseconds && statistics.Min < until.Nanoseconds;
    }

    #endregion
}
