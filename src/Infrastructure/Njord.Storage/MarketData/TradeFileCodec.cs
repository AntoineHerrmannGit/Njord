using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using ParquetSharp;

namespace Njord.Storage.MarketData;

/// <summary>Day files of trades (docs/05-format-market-data.md §3.2).</summary>
internal sealed class TradeFileCodec : IDayFileCodec<Trade>
{
    public void Write(Stream stream, HistoryDay<Trade> day)
    {
        Column[] columns =
        [
            ParquetColumns.InstrumentColumn("instrument_id"),
            ParquetColumns.TimestampColumn("exchange_time"),
            ParquetColumns.TimestampColumn("receive_time"),
            ParquetColumns.PriceColumn("price"),
            ParquetColumns.QuantityColumn("size"),
        ];
        using var properties = ParquetColumns.Properties("exchange_time", "receive_time");
        using var file = new ParquetFileWriter(stream, columns, LogicalTypeFactory.Default, properties, DayFileMetadata.Of(day), leaveOpen: true);
        var instruments = new int[ParquetColumns.RowGroupRows];
        var values = new long[ParquetColumns.RowGroupRows];
        var trades = day.Events.Span;
        for (var start = 0; start < trades.Length; start += ParquetColumns.RowGroupRows)
        {
            var rows = trades.Slice(start, Math.Min(ParquetColumns.RowGroupRows, trades.Length - start));
            using var rowGroup = file.AppendRowGroup();
            for (var index = 0; index < rows.Length; index++)
            {
                instruments[index] = rows[index].Instrument.Value;
            }

            ParquetColumns.WriteInts(rowGroup, instruments.AsSpan(0, rows.Length));
            for (var index = 0; index < rows.Length; index++)
            {
                values[index] = rows[index].ExchangeTime.Nanoseconds;
            }

            ParquetColumns.WriteLongs(rowGroup, values.AsSpan(0, rows.Length));
            for (var index = 0; index < rows.Length; index++)
            {
                values[index] = rows[index].ReceiveTime.Nanoseconds;
            }

            ParquetColumns.WriteLongs(rowGroup, values.AsSpan(0, rows.Length));
            for (var index = 0; index < rows.Length; index++)
            {
                values[index] = rows[index].Price.Raw;
            }

            ParquetColumns.WriteLongs(rowGroup, values.AsSpan(0, rows.Length));
            for (var index = 0; index < rows.Length; index++)
            {
                values[index] = rows[index].Size.Raw;
            }

            ParquetColumns.WriteLongs(rowGroup, values.AsSpan(0, rows.Length));
        }

        file.Close();
    }

    public HistoryDay<Trade> Read(Stream stream, SeriesKey series, DateOnly day, bool isComplete)
    {
        using var file = new ParquetFileReader(stream, leaveOpen: true);
        var provenance = DayFileMetadata.ReadProvenance(file.FileMetaData.KeyValueMetadata);
        var instrumentColumn = ParquetColumns.IndexOf(file, "instrument_id");
        var exchangeTimeColumn = ParquetColumns.IndexOf(file, "exchange_time");
        var receiveTimeColumn = ParquetColumns.IndexOf(file, "receive_time");
        var priceColumn = ParquetColumns.IndexOf(file, "price");
        var sizeColumn = ParquetColumns.IndexOf(file, "size");
        var trades = new Trade[file.FileMetaData.NumRows];
        var largest = ParquetColumns.LargestRowGroup(file);
        var instruments = new int[largest];
        var exchangeTimes = new long[largest];
        var receiveTimes = new long[largest];
        var prices = new long[largest];
        var sizes = new long[largest];
        var next = 0;
        for (var group = 0; group < file.FileMetaData.NumRowGroups; group++)
        {
            using var rowGroup = file.RowGroup(group);
            var rows = (int)rowGroup.MetaData.NumRows;
            ParquetColumns.ReadInts(rowGroup, instrumentColumn, instruments.AsSpan(0, rows));
            ParquetColumns.ReadLongs(rowGroup, exchangeTimeColumn, exchangeTimes.AsSpan(0, rows));
            ParquetColumns.ReadLongs(rowGroup, receiveTimeColumn, receiveTimes.AsSpan(0, rows));
            ParquetColumns.ReadLongs(rowGroup, priceColumn, prices.AsSpan(0, rows));
            ParquetColumns.ReadLongs(rowGroup, sizeColumn, sizes.AsSpan(0, rows));
            for (var index = 0; index < rows; index++)
            {
                trades[next] = new Trade(
                    new InstrumentId(instruments[index]),
                    new Timestamp(exchangeTimes[index]),
                    new Timestamp(receiveTimes[index]),
                    new Price(prices[index]),
                    new Quantity(sizes[index]));
                next++;
            }
        }

        return new HistoryDay<Trade>(series, day, provenance, isComplete, trades);
    }
}
