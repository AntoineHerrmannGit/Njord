using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// The history downloaded is kept on disk: it outlives the application, is shared by the processes of the desk, and
/// its files can be read by any Parquet tool.
/// </summary>
public sealed class HistoryOnDiskTests : IDisposable
{
    private static readonly DataSource _polygon = new("POLYGON");
    private static readonly SeriesKey _appleTrades = new(new InstrumentId(1842), MarketDataType.Trades, _polygon);
    private static readonly DateOnly _monday = new(2026, 12, 14);
    private static readonly DateOnly _friday = new(2026, 12, 18);

    private readonly string _dataFolder = Directory.CreateTempSubdirectory("njord-history-").FullName;
    private readonly ReplayClock _clock = new(At(_friday, 18, 0));
    private readonly PayingProvider _vendor;

    public HistoryOnDiskTests()
    {
        _vendor = new PayingProvider(_clock, _polygon);
    }

    public void Dispose()
        => Directory.Delete(_dataFolder, recursive: true);

    [Fact]
    public async Task Week_downloaded_before_a_restart_is_not_paid_again()
    {
        // Given the trades of Apple from Monday to Thursday, loaded on Friday evening
        _vendor.Publish(_monday, AppleTrades(_monday));
        await ReadTradesAsync(StartApplication(), _monday, _friday.AddDays(-1));

        // When the application is restarted the next morning and a backtest reads the same days
        _clock.TryAdvanceTo(At(_friday.AddDays(1), 9, 0));
        var afterRestart = await ReadTradesAsync(StartApplication(), _monday, _friday.AddDays(-1));

        // Then the days come from the disk, with their prices, and the vendor billed each day once
        Assert.Equal(AppleTrades(_monday), afterRestart);
        Assert.Equal(4, _vendor.BilledDays);
    }

    [Fact]
    public async Task Each_version_is_a_parquet_file_named_after_its_day()
    {
        // Given Monday's trades loaded on Friday evening
        _vendor.Publish(_monday, AppleTrades(_monday));

        // When they are read through the history
        await ReadTradesAsync(StartApplication(), _monday, _monday);

        // Then a single Parquet file holds them, in the folder of the series and year
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_dataFolder, "marketdata", "trades", "POLYGON", "1842", "2026")));
        Assert.Equal("2026-12-14.v20261218T180000000000000Z.complete.4.parquet", Path.GetFileName(file));
    }

    private HistoricalDataService StartApplication()
        => new(new ParquetMarketDataStore(new LocalDiskBackend(_dataFolder)), new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([_vendor]), new NoMarketDataCache(), _clock);

    private static Trade[] AppleTrades(DateOnly day)
    {
        var open = At(day, 14, 30);
        var trades = new Trade[4];
        for (var index = 0; index < trades.Length; index++)
        {
            var time = open + TimeSpanNs.FromSeconds(index) + new TimeSpanNs(index + 1);
            trades[index] = new Trade(_appleTrades.Instrument, time, time, Price.FromDecimal(250.123456789m), Quantity.FromDecimal(100.5m));
        }

        return trades;
    }

    private static Timestamp At(DateOnly day, int hour, int minute)
        => DayRange.StartOf(day) + TimeSpanNs.FromSeconds((hour * 3_600) + (minute * 60));

    private static async Task<List<Trade>> ReadTradesAsync(HistoricalDataService history, DateOnly first, DateOnly last)
    {
        var result = await history.GetAsync<Trade>(
            _appleTrades, DayRange.StartOf(first), DayRange.StartOf(last.AddDays(1)), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        var trades = new List<Trade>();
        await foreach (var day in result.Days.WithCancellation(TestContext.Current.CancellationToken))
        {
            trades.AddRange(day.Events.ToArray());
        }

        return trades;
    }
}
