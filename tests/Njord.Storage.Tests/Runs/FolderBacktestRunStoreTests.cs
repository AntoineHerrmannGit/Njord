using System.Text.Json;
using Njord.Backtest.Preparation;
using Njord.Backtest.Results;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Simulation;
using Njord.Portfolio;
using Njord.Storage.Backends;
using Njord.Storage.Runs;
using ParquetSharp;

namespace Njord.Storage.Tests.Runs;

public sealed class FolderBacktestRunStoreTests : IDisposable
{
    private static readonly DateOnly _day = new(2026, 12, 14);
    private static readonly Timestamp _time = Timestamp.FromDateTime(new DateTime(2026, 12, 14, 15, 30, 0, DateTimeKind.Utc));
    private static readonly InstrumentId _share = new(1);
    private static readonly Currency _dollar = new("USD");

    private readonly TemporaryFolder _folder = new();
    private readonly FolderBacktestRunStore _store;

    public FolderBacktestRunStoreTests()
        => _store = new FolderBacktestRunStore(new LocalDiskBackend(_folder.Path));

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public async Task Run_is_a_folder_that_anyone_can_read()
    {
        await _store.SaveAsync(Manifest("run-1"), Result(), TestContext.Current.CancellationToken);

        var manifest = ReadJson("run-1/manifest.json");
        Assert.Equal("run-1", manifest.GetProperty("id").GetString());
        Assert.Equal("2026-12-14", manifest.GetProperty("firstDay").GetString());
        Assert.Equal("2026-12-14T15:30:00Z", manifest.GetProperty("createdAt").GetString());
        Assert.Equal("20", manifest.GetProperty("parameters").GetProperty("window").GetString());
        Assert.Equal("TradedThrough", manifest.GetProperty("fills").GetProperty("limitRule").GetString());
        var instrument = manifest.GetProperty("instruments")[0];
        Assert.Equal("#1/bars-1d/TEST", instrument.GetProperty("priceSeries").GetString());
        Assert.Equal(1m, instrument.GetProperty("commission").GetProperty("perOrder").GetDecimal());

        var lines = File.ReadAllLines(PathOf("run-1/journal.jsonl"));
        Assert.Equal(
            ["""{"time":"2026-12-14T15:30:00Z","kind":"Submitted","instrument":"#1","order":1,"side":"Buy","quantity":"10","detail":"Market Day"}"""], lines);
        Assert.Equal(5m, ReadJson("run-1/trades.json")[0].GetProperty("profitInBase").GetDecimal());
        Assert.Equal(1_005m, ReadJson("run-1/statistics.json").GetProperty("finalEquity").GetDecimal());
        Assert.Equal(0, ReadJson("run-1/positions.json").GetArrayLength());
    }

    [Fact]
    public async Task Daily_values_are_in_columns()
    {
        await _store.SaveAsync(Manifest("run-1"), Result(), TestContext.Current.CancellationToken);

        using var file = new ParquetFileReader(PathOf("run-1/equity.parquet"));
        using var rowGroup = file.RowGroup(0);
        using var days = rowGroup.Column(0).LogicalReader<Date>();
        using var values = rowGroup.Column(1).LogicalReader<decimal>();
        Assert.Equal([new Date(2026, 12, 14)], days.ReadAll(1));
        Assert.Equal([1_005.333333m], values.ReadAll(1));
        Assert.Equal("is_complete", file.FileMetaData.Schema.Column(7).Name);
    }

    [Fact]
    public async Task Run_is_never_replaced_and_its_name_is_safe()
    {
        await _store.SaveAsync(Manifest("run-1"), Result(), TestContext.Current.CancellationToken);

        Assert.True(_store.Contains("run-1"));
        Assert.False(_store.Contains("run-2"));
        await Assert.ThrowsAsync<IOException>(() => _store.SaveAsync(Manifest("run-1"), Result(), TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => Manifest("../elsewhere"));
    }

    private static BacktestManifest Manifest(string id)
    {
        var share = new Instrument(
            _share, "Apple", new Venue("XNYS"), _dollar, QuoteConvention.Price, ValidityPeriod.Since(Timestamp.UnixEpoch), null, new EquityTerms(EquityKind.CommonStock));
        var series = new SeriesKey(_share, MarketDataType.Bars(BarPeriod.OneDay), new DataSource("TEST"));
        var definition = new BacktestDefinition
        {
            Instruments = [share],
            PriceSeries = new Dictionary<InstrumentId, SeriesKey> { [_share] = series },
            WatchedSeries = [series],
            Days = new DayRange(_day, _day),
            AsOf = _time,
            InitialCash = new Money(1_000m, _dollar),
            Commissions = new Dictionary<InstrumentId, CommissionSchedule> { [_share] = new() { PerOrder = 1m } },
        };
        return new BacktestManifest(id, definition, "Test 1.0", new Dictionary<string, string> { ["window"] = "20" }, _time, "1.0.0");
    }

    private static BacktestResult Result()
    {
        var submission = OrderEvent.Submitted(
            new OrderId(1), _time, OrderRequest.Market(_share, OrderSide.Buy, Quantity.FromDecimal(10m), TimeInForce.Day), Timestamp.MaxValue);
        var statistics = new PerformanceStatistics
        {
            FinalEquity = 1_005m,
            Profit = 5m,
            Fees = 1m,
            MonthlyReturns = [],
            Trades = new TradeStatistics { Count = 1 },
            IncompleteDays = 0,
        };
        return new BacktestResult(
            new Money(1_000m, _dollar),
            [new EquityPoint(_day, 1_005.3333333333m, 1_005m, 0m, 0m, 0m, 1m, IsComplete: true)],
            [new RoundTrip(_share, OrderSide.Buy, _time, _time, new Money(5m, _dollar), 5m)],
            new List<Position>(),
            [JournalEntry.Of(Order.From(in submission), in submission)],
            statistics);
    }

    private string PathOf(string file)
        => Path.Combine(_folder.Path, "runs", file);

    private JsonElement ReadJson(string file)
        => JsonElement.Parse(File.ReadAllText(PathOf(file)));
}
