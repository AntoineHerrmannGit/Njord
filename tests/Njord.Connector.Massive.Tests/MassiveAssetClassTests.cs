using System.Globalization;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Connector.Massive.Tests.MassiveSamples;

namespace Njord.Connector.Massive.Tests;

/// <summary>Each class of instrument is asked at its own endpoints, and refused without a call where Massive has none.</summary>
public sealed class MassiveAssetClassTests : IDisposable
{
    private static readonly InstrumentId _instrument = new(9);
    private static readonly MarketDataType _minuteBars = MarketDataType.Bars(BarPeriod.OneMinute);

    private readonly MassiveSamples _massive = new();

    public void Dispose()
        => _massive.Dispose();

    #region Futures

    [Theory]
    [InlineData(30, "30sec")]
    [InlineData(300, "5min")]
    [InlineData(7_200, "2hour")]
    public async Task Bars_of_a_future_are_asked_at_the_endpoint_of_futures(int seconds, string resolution)
    {
        _massive.Codes.Set(_instrument, "GCJ5", NjordSymbolClass.Future);
        var start = At(Monday, 14, 0);
        var period = new BarPeriod(TimeSpanNs.FromSeconds(seconds));
        _massive.Server.Answer(
            string.Create(CultureInfo.InvariantCulture, $"futures/v1/aggs/GCJ5?resolution={resolution}&window_start.gte={StartOf(Monday).Nanoseconds}&window_start.lt={StartOf(Monday.AddDays(1)).Nanoseconds}&sort=window_start.asc&limit=50000"),
            $$"""{"status":"OK","results":[{"ticker":"GCJ5","window_start":{{start.Nanoseconds}},"open":2900.1,"high":2905,"low":2899.5,"close":2904.2,"volume":412,"transactions":300}]}""");

        var response = await FetchAsync<Bar>(MarketDataType.Bars(period));

        Assert.True(response.IsSuccess, response.Failure?.Message);
        Assert.Equal(
            new Bar(_instrument, period, start, Price.FromDecimal(2900.1m), Price.FromDecimal(2905m), Price.FromDecimal(2899.5m), Price.FromDecimal(2904.2m), Quantity.FromDecimal(412m)),
            Assert.Single(response.Days[0].Events.ToArray()));
        Assert.Equal("massive:futures/v1/aggs", response.Provenance!.Dataset);
    }

    [Fact]
    public async Task Trades_of_a_future_are_timed_by_the_exchange()
    {
        _massive.Codes.Set(_instrument, "GCJ5", NjordSymbolClass.Future);
        var time = At(Monday, 14, 0);
        _massive.Server.Answer(FutureTicks("trades"), $$"""{"status":"OK","results":[{"timestamp":{{time.Nanoseconds}},"price":2900.1,"size":3}]}""");

        var response = await FetchAsync<Trade>(MarketDataType.Trades);

        Assert.True(response.IsSuccess, response.Failure?.Message);
        Assert.Equal(new Trade(_instrument, time, time, Price.FromDecimal(2900.1m), Quantity.FromDecimal(3m)), Assert.Single(response.Days[0].Events.ToArray()));
    }

    [Fact]
    public async Task Quotes_of_a_future_have_their_sizes_in_contracts()
    {
        _massive.Codes.Set(_instrument, "GCJ5", NjordSymbolClass.Future);
        var time = At(Monday, 14, 0);
        _massive.Server.Answer(FutureTicks("quotes"), $$"""{"status":"OK","results":[{"timestamp":{{time.Nanoseconds}},"bid_price":2900,"bid_size":4,"ask_price":2900.1,"ask_size":7}]}""");

        var response = await FetchAsync<Quote>(MarketDataType.Quotes);

        Assert.True(response.IsSuccess, response.Failure?.Message);
        Assert.Equal(
            new Quote(_instrument, time, time, Price.FromDecimal(2900m), Quantity.FromDecimal(4m), Price.FromDecimal(2900.1m), Quantity.FromDecimal(7m)),
            Assert.Single(response.Days[0].Events.ToArray()));
    }

    #endregion

    #region Indices and currencies

    [Fact]
    public async Task Bars_of_an_index_have_no_volume()
    {
        _massive.Codes.Set(_instrument, "I:NDX", NjordSymbolClass.Index);
        var start = At(Monday, 14, 30);
        _massive.Server.Answer(
            string.Create(CultureInfo.InvariantCulture, $"v2/aggs/ticker/I%3ANDX/range/1/minute/{StartOf(Monday).Nanoseconds / 1_000_000}/{(StartOf(Monday.AddDays(1)).Nanoseconds / 1_000_000) - 1}?adjusted=false&sort=asc&limit=50000"),
            $$"""{"status":"OK","results":[{"t":{{start.Nanoseconds / 1_000_000}},"o":25000.5,"h":25010,"l":24990,"c":25005.25}]}""");

        var response = await FetchAsync<Bar>(_minuteBars);

        Assert.True(response.IsSuccess, response.Failure?.Message);
        var bar = Assert.Single(response.Days[0].Events.ToArray());
        Assert.Equal(Price.FromDecimal(25005.25m), bar.Close);
        Assert.Equal(Quantity.Zero, bar.Volume);
    }

    [Fact]
    public async Task Quotes_of_a_currency_pair_have_no_size_and_the_time_of_their_giver()
    {
        _massive.Codes.Set(_instrument, "C:EURUSD", NjordSymbolClass.Fx);
        var time = At(Monday, 14, 0);
        _massive.Server.Answer(
            string.Create(CultureInfo.InvariantCulture, $"v3/quotes/C%3AEURUSD?timestamp.gte={StartOf(Monday).Nanoseconds}&timestamp.lt={StartOf(Monday.AddDays(1)).Nanoseconds}&order=asc&sort=timestamp&limit=50000"),
            $$"""{"status":"OK","results":[{"participant_timestamp":{{time.Nanoseconds}},"bid_price":1.0729,"bid_exchange":48,"ask_price":1.073,"ask_exchange":48}]}""");

        var response = await FetchAsync<Quote>(MarketDataType.Quotes);

        Assert.True(response.IsSuccess, response.Failure?.Message);
        Assert.Equal(
            new Quote(_instrument, time, time, Price.FromDecimal(1.0729m), Quantity.Zero, Price.FromDecimal(1.073m), Quantity.Zero),
            Assert.Single(response.Days[0].Events.ToArray()));
    }

    [Theory]
    [InlineData("I:NDX", NjordSymbolClass.Index)]
    [InlineData("C:EURUSD", NjordSymbolClass.Fx)]
    [InlineData("AAPL", NjordSymbolClass.None)]
    public async Task Trades_that_massive_does_not_have_are_refused_without_calling(string code, NjordSymbolClass instrumentClass)
    {
        _massive.Codes.Set(_instrument, code, instrumentClass);

        var response = await FetchAsync<Trade>(MarketDataType.Trades);

        Assert.Equal(ProviderFailureReason.NotCovered, response.Failure!.Reason);
        Assert.Contains(code, response.Failure.Message, StringComparison.Ordinal);
        Assert.Empty(_massive.Server.Requests);
    }

    [Fact]
    public async Task Quotes_of_an_index_are_refused_without_calling()
    {
        _massive.Codes.Set(_instrument, "I:NDX", NjordSymbolClass.Index);

        var response = await FetchAsync<Quote>(MarketDataType.Quotes);

        Assert.Equal(ProviderFailureReason.NotCovered, response.Failure!.Reason);
        Assert.Empty(_massive.Server.Requests);
    }

    #endregion

    [Fact]
    public async Task Daily_bars_of_a_future_are_not_offered_and_cost_no_call()
    {
        _massive.Codes.Set(_instrument, "GCJ5", NjordSymbolClass.Future);

        var response = await FetchAsync<Bar>(MarketDataType.Bars(BarPeriod.OneDay));

        Assert.Equal(ProviderFailureReason.NotCovered, response.Failure!.Reason);
        Assert.Contains("exchange session", response.Failure.Message, StringComparison.Ordinal);
        Assert.Empty(_massive.Server.Requests);
    }

    private Task<ProviderResponse<TEvent>> FetchAsync<TEvent>(MarketDataType type)
        where TEvent : struct, IMarketDataEvent
        => _massive.Provider.FetchAsync<TEvent>(new SeriesKey(_instrument, type, MassiveSource), new DayRange(Monday, Monday), TestContext.Current.CancellationToken);

    private static string FutureTicks(string endpoint)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"futures/v1/{endpoint}/GCJ5?timestamp.gte={StartOf(Monday).Nanoseconds}&timestamp.lt={StartOf(Monday.AddDays(1)).Nanoseconds}&sort=timestamp.asc&limit=50000");
}
