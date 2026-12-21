using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using ParquetSharp;

namespace Njord.Storage.MarketData;

/// <summary>Day files of best bids and offers (docs/05-format-market-data.md §3.3); an empty side is null.</summary>
internal sealed class QuoteFileCodec : IDayFileCodec<Quote>
{
    public void Write(Stream stream, HistoryDay<Quote> day)
    {
        Column[] columns =
        [
            ParquetColumns.InstrumentColumn("instrument_id"),
            ParquetColumns.TimestampColumn("exchange_time"),
            ParquetColumns.TimestampColumn("receive_time"),
            ParquetColumns.OptionalPriceColumn("bid"),
            ParquetColumns.QuantityColumn("bid_size"),
            ParquetColumns.OptionalPriceColumn("ask"),
            ParquetColumns.QuantityColumn("ask_size"),
        ];
        using var properties = ParquetColumns.Properties("exchange_time", "receive_time");
        using var file = new ParquetFileWriter(stream, columns, LogicalTypeFactory.Default, properties, DayFileMetadata.Of(day), leaveOpen: true);
        var instruments = new int[ParquetColumns.RowGroupRows];
        var values = new long[ParquetColumns.RowGroupRows];
        var levels = new short[ParquetColumns.RowGroupRows];
        var prices = new Price[ParquetColumns.RowGroupRows];
        var quotes = day.Events.Span;
        for (var start = 0; start < quotes.Length; start += ParquetColumns.RowGroupRows)
        {
            var rows = quotes.Slice(start, Math.Min(ParquetColumns.RowGroupRows, quotes.Length - start));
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
                prices[index] = rows[index].Bid;
            }

            ParquetColumns.WriteOptionalPrices(rowGroup, prices.AsSpan(0, rows.Length), values, levels);
            for (var index = 0; index < rows.Length; index++)
            {
                values[index] = rows[index].BidSize.Raw;
            }

            ParquetColumns.WriteLongs(rowGroup, values.AsSpan(0, rows.Length));
            for (var index = 0; index < rows.Length; index++)
            {
                prices[index] = rows[index].Ask;
            }

            ParquetColumns.WriteOptionalPrices(rowGroup, prices.AsSpan(0, rows.Length), values, levels);
            for (var index = 0; index < rows.Length; index++)
            {
                values[index] = rows[index].AskSize.Raw;
            }

            ParquetColumns.WriteLongs(rowGroup, values.AsSpan(0, rows.Length));
        }

        file.Close();
    }

    public HistoryDay<Quote> Read(Stream stream, SeriesKey series, DateOnly day, bool isComplete)
    {
        using var file = new ParquetFileReader(stream, leaveOpen: true);
        var provenance = DayFileMetadata.ReadProvenance(file.FileMetaData.KeyValueMetadata);
        var instrumentColumn = ParquetColumns.IndexOf(file, "instrument_id");
        var exchangeTimeColumn = ParquetColumns.IndexOf(file, "exchange_time");
        var receiveTimeColumn = ParquetColumns.IndexOf(file, "receive_time");
        var bidColumn = ParquetColumns.IndexOf(file, "bid");
        var bidSizeColumn = ParquetColumns.IndexOf(file, "bid_size");
        var askColumn = ParquetColumns.IndexOf(file, "ask");
        var askSizeColumn = ParquetColumns.IndexOf(file, "ask_size");
        var quotes = new Quote[file.FileMetaData.NumRows];
        var largest = ParquetColumns.LargestRowGroup(file);
        var instruments = new int[largest];
        var exchangeTimes = new long[largest];
        var receiveTimes = new long[largest];
        var bids = new Price[largest];
        var bidSizes = new long[largest];
        var asks = new Price[largest];
        var askSizes = new long[largest];
        var values = new long[largest];
        var levels = new short[largest];
        var next = 0;
        for (var group = 0; group < file.FileMetaData.NumRowGroups; group++)
        {
            using var rowGroup = file.RowGroup(group);
            var rows = (int)rowGroup.MetaData.NumRows;
            ParquetColumns.ReadInts(rowGroup, instrumentColumn, instruments.AsSpan(0, rows));
            ParquetColumns.ReadLongs(rowGroup, exchangeTimeColumn, exchangeTimes.AsSpan(0, rows));
            ParquetColumns.ReadLongs(rowGroup, receiveTimeColumn, receiveTimes.AsSpan(0, rows));
            ParquetColumns.ReadOptionalPrices(rowGroup, bidColumn, bids.AsSpan(0, rows), values, levels);
            ParquetColumns.ReadLongs(rowGroup, bidSizeColumn, bidSizes.AsSpan(0, rows));
            ParquetColumns.ReadOptionalPrices(rowGroup, askColumn, asks.AsSpan(0, rows), values, levels);
            ParquetColumns.ReadLongs(rowGroup, askSizeColumn, askSizes.AsSpan(0, rows));
            for (var index = 0; index < rows; index++)
            {
                quotes[next] = new Quote(
                    new InstrumentId(instruments[index]),
                    new Timestamp(exchangeTimes[index]),
                    new Timestamp(receiveTimes[index]),
                    bids[index],
                    new Quantity(bidSizes[index]),
                    asks[index],
                    new Quantity(askSizes[index]));
                next++;
            }
        }

        return new HistoryDay<Quote>(series, day, provenance, isComplete, quotes);
    }
}
