using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Storage.MarketData;
using ParquetSharp;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Storage.Tests.MarketData;

public sealed class DayFileCodecTests
{
    private static readonly int[] _conditions = [1, 2, 3];
    private static readonly DataProvenance _provenance = RetrievedAt(At(Monday, 23, 0) + new TimeSpanNs(7));

    [Fact]
    public void Quotes_read_back_with_their_empty_sides()
    {
        var series = new SeriesKey(AppleTrades.Instrument, MarketDataType.Quotes, Polygon);
        var time = At(Monday, 14, 30);
        Quote[] quotes =
        [
            new(series.Instrument, time, time + new TimeSpanNs(1), Price.FromDecimal(249.99m), Quantity.FromDecimal(300m), Price.FromDecimal(250.01m), Quantity.FromDecimal(100m)),
            new(series.Instrument, time + new TimeSpanNs(5), time + new TimeSpanNs(9), Price.Undefined, Quantity.Zero, Price.FromDecimal(250.02m), Quantity.FromDecimal(50m)),
            new(series.Instrument, time + new TimeSpanNs(8), time + new TimeSpanNs(9), Price.FromDecimal(249.98m), Quantity.FromDecimal(10m), Price.Undefined, Quantity.Zero),
        ];

        var read = RoundTrip(new QuoteFileCodec(), new HistoryDay<Quote>(series, Monday, _provenance, true, quotes));

        Assert.Equal(quotes, read.Events.ToArray());
        Assert.Equal(_provenance, read.Provenance);
    }

    [Fact]
    public void Bars_read_back_with_the_period_of_their_series()
    {
        var series = new SeriesKey(AppleTrades.Instrument, MarketDataType.Bars(BarPeriod.OneMinute), Polygon);
        var bars = Enumerable.Range(0, 390)
            .Select(minute => new Bar(
                series.Instrument,
                BarPeriod.OneMinute,
                At(Monday, 14, 30) + TimeSpanNs.FromSeconds(minute * 60),
                Price.FromDecimal(250m),
                Price.FromDecimal(250.5m + minute),
                Price.FromDecimal(249.5m),
                Price.FromDecimal(250.25m),
                Quantity.FromDecimal(1_000m + minute)))
            .ToArray();

        var read = RoundTrip(new BarFileCodec(), new HistoryDay<Bar>(series, Monday, _provenance, true, bars));

        Assert.Equal(bars, read.Events.ToArray());
    }

    [Fact]
    public void Day_without_events_reads_back_empty()
    {
        var read = RoundTrip(new TradeFileCodec(), new HistoryDay<Trade>(AppleTrades, Monday, _provenance, false, Array.Empty<Trade>()));

        Assert.True(read.Events.IsEmpty);
        Assert.False(read.IsComplete);
    }

    [Fact]
    public void File_of_a_later_schema_with_columns_added_and_reordered_still_reads()
    {
        var trades = Trades(Monday, 3);
        var original = new HistoryDay<Trade>(AppleTrades, Monday, _provenance, true, trades);
        using var stream = new MemoryStream();
        Column[] columns =
        [
            new Column<long>("price", LogicalType.Decimal(18, 9)),
            new Column<int>("conditions"),
            new Column<long>("size", LogicalType.Decimal(18, 6)),
            new Column<long>("receive_time", LogicalType.Timestamp(true, TimeUnit.Nanos)),
            new Column<long>("exchange_time", LogicalType.Timestamp(true, TimeUnit.Nanos)),
            new Column<int>("instrument_id"),
        ];
        var metadata = DayFileMetadata.Of(original);
        metadata["njord.schema_version"] = "2";
        using (var properties = new WriterPropertiesBuilder().Build())
        using (var file = new ParquetFileWriter(stream, columns, LogicalTypeFactory.Default, properties, metadata, leaveOpen: true))
        {
            using var rowGroup = file.AppendRowGroup();
            Write(rowGroup, trades.Select(trade => trade.Price.Raw).ToArray());
            Write(rowGroup, _conditions);
            Write(rowGroup, trades.Select(trade => trade.Size.Raw).ToArray());
            Write(rowGroup, trades.Select(trade => trade.ReceiveTime.Nanoseconds).ToArray());
            Write(rowGroup, trades.Select(trade => trade.ExchangeTime.Nanoseconds).ToArray());
            Write(rowGroup, trades.Select(trade => trade.Instrument.Value).ToArray());
            file.Close();
        }

        stream.Position = 0;
        var read = new TradeFileCodec().Read(stream, AppleTrades, Monday, isComplete: true);

        Assert.Equal(trades, read.Events.ToArray());
    }

    [Fact]
    public void File_without_its_provenance_is_refused()
    {
        using var stream = new MemoryStream();
        using (var properties = new WriterPropertiesBuilder().Build())
        using (var file = new ParquetFileWriter(stream, [new Column<int>("instrument_id")], LogicalTypeFactory.Default, properties, keyValueMetadata: null, leaveOpen: true))
        {
            file.Close();
        }

        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => new TradeFileCodec().Read(stream, AppleTrades, Monday, isComplete: true));
    }

    private static HistoryDay<TEvent> RoundTrip<TEvent>(IDayFileCodec<TEvent> codec, HistoryDay<TEvent> day)
        where TEvent : struct, IMarketDataEvent
    {
        using var stream = new MemoryStream();
        codec.Write(stream, day);
        stream.Position = 0;
        return codec.Read(stream, day.Series, day.Day, day.IsComplete);
    }

    private static void Write<TValue>(RowGroupWriter rowGroup, TValue[] values)
        where TValue : unmanaged
    {
        using var writer = (ColumnWriter<TValue>)rowGroup.NextColumn();
        writer.WriteBatch(values);
    }
}
