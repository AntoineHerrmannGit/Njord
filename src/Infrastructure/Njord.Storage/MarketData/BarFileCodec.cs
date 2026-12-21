using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using ParquetSharp;

namespace Njord.Storage.MarketData;

/// <summary>Day files of time bars (docs/05-format-market-data.md §3.4); the period is the one of the series.</summary>
internal sealed class BarFileCodec : IDayFileCodec<Bar>
{
    private static readonly string[] _priceColumns = ["open", "high", "low", "close"];

    public void Write(Stream stream, HistoryDay<Bar> day)
    {
        Column[] columns =
        [
            ParquetColumns.InstrumentColumn("instrument_id"),
            ParquetColumns.TimestampColumn("start"),
            ParquetColumns.PriceColumn("open"),
            ParquetColumns.PriceColumn("high"),
            ParquetColumns.PriceColumn("low"),
            ParquetColumns.PriceColumn("close"),
            ParquetColumns.QuantityColumn("volume"),
        ];
        using var properties = ParquetColumns.Properties("start");
        using var file = new ParquetFileWriter(stream, columns, LogicalTypeFactory.Default, properties, DayFileMetadata.Of(day), leaveOpen: true);
        var instruments = new int[ParquetColumns.RowGroupRows];
        var values = new long[ParquetColumns.RowGroupRows];
        var bars = day.Events.Span;
        for (var start = 0; start < bars.Length; start += ParquetColumns.RowGroupRows)
        {
            var rows = bars.Slice(start, Math.Min(ParquetColumns.RowGroupRows, bars.Length - start));
            using var rowGroup = file.AppendRowGroup();
            for (var index = 0; index < rows.Length; index++)
            {
                instruments[index] = rows[index].Instrument.Value;
            }

            ParquetColumns.WriteInts(rowGroup, instruments.AsSpan(0, rows.Length));
            for (var column = 0; column < 6; column++)
            {
                for (var index = 0; index < rows.Length; index++)
                {
                    values[index] = ValueOf(rows[index], column);
                }

                ParquetColumns.WriteLongs(rowGroup, values.AsSpan(0, rows.Length));
            }
        }

        file.Close();
    }

    public HistoryDay<Bar> Read(Stream stream, SeriesKey series, DateOnly day, bool isComplete)
    {
        if (series.Type.BarPeriod is null)
        {
            throw new ArgumentException($"{series} is not a series of bars.", nameof(series));
        }

        var period = series.Type.BarPeriod.Value;
        using var file = new ParquetFileReader(stream, leaveOpen: true);
        var provenance = DayFileMetadata.ReadProvenance(file.FileMetaData.KeyValueMetadata);
        var instrumentColumn = ParquetColumns.IndexOf(file, "instrument_id");
        var startColumn = ParquetColumns.IndexOf(file, "start");
        var priceColumns = _priceColumns.Select(name => ParquetColumns.IndexOf(file, name)).ToArray();
        var volumeColumn = ParquetColumns.IndexOf(file, "volume");
        var bars = new Bar[file.FileMetaData.NumRows];
        var largest = ParquetColumns.LargestRowGroup(file);
        var instruments = new int[largest];
        var starts = new long[largest];
        var prices = priceColumns.Select(_ => new long[largest]).ToArray();
        var volumes = new long[largest];
        var next = 0;
        for (var group = 0; group < file.FileMetaData.NumRowGroups; group++)
        {
            using var rowGroup = file.RowGroup(group);
            var rows = (int)rowGroup.MetaData.NumRows;
            ParquetColumns.ReadInts(rowGroup, instrumentColumn, instruments.AsSpan(0, rows));
            ParquetColumns.ReadLongs(rowGroup, startColumn, starts.AsSpan(0, rows));
            for (var price = 0; price < priceColumns.Length; price++)
            {
                ParquetColumns.ReadLongs(rowGroup, priceColumns[price], prices[price].AsSpan(0, rows));
            }

            ParquetColumns.ReadLongs(rowGroup, volumeColumn, volumes.AsSpan(0, rows));
            for (var index = 0; index < rows; index++)
            {
                bars[next] = new Bar(
                    new InstrumentId(instruments[index]),
                    period,
                    new Timestamp(starts[index]),
                    new Price(prices[0][index]),
                    new Price(prices[1][index]),
                    new Price(prices[2][index]),
                    new Price(prices[3][index]),
                    new Quantity(volumes[index]));
                next++;
            }
        }

        return new HistoryDay<Bar>(series, day, provenance, isComplete, bars);
    }

    private static long ValueOf(Bar bar, int column)
        => column switch
        {
            0 => bar.Start.Nanoseconds,
            1 => bar.Open.Raw,
            2 => bar.High.Raw,
            3 => bar.Low.Raw,
            4 => bar.Close.Raw,
            _ => bar.Volume.Raw,
        };
}
