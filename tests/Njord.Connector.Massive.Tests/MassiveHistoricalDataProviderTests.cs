using System.Globalization;
using System.Net;
using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Connector.Massive.Tests.MassiveSamples;

namespace Njord.Connector.Massive.Tests;

public sealed class MassiveHistoricalDataProviderTests : IDisposable
{
    private readonly MassiveSamples _massive = new();

    public void Dispose()
        => _massive.Dispose();

    [Fact]
    public async Task Trades_of_a_run_of_days_are_read_page_after_page_and_cut_into_days()
    {
        var monday = At(Monday, 14, 30).Nanoseconds;
        var wednesday = At(Monday.AddDays(2), 15, 0).Nanoseconds;
        _massive.Server.Answer(
            TradesAddress(Monday, Monday.AddDays(2)),
            $$"""
            {"status":"OK","request_id":"a","next_url":"https://api.massive.com/v3/trades/AAPL?cursor=page2","results":[
              {"sip_timestamp":{{monday}},"participant_timestamp":{{monday - 400}},"price":250.12,"size":100,"decimal_size":"100.5","exchange":4,"conditions":[12]}
            ]}
            """);
        _massive.Server.Answer(
            "v3/trades/AAPL?cursor=page2",
            $$"""
            {"status":"OK","request_id":"b","results":[
              {"sip_timestamp":{{monday + 7}},"price":250.13,"size":3},
              {"sip_timestamp":{{wednesday}},"price":251,"size":200}
            ]}
            """);

        var response = await FetchAsync<Trade>(AppleTrades, Monday, Monday.AddDays(2));

        Assert.True(response.IsSuccess);
        Assert.Equal([Monday, Monday.AddDays(1), Monday.AddDays(2)], response.Days.Select(day => day.Day));
        var mondayTrades = response.Days[0].Events.ToArray();
        Assert.Equal(new Trade(Apple, new Timestamp(monday), new Timestamp(monday), Price.FromDecimal(250.12m), Quantity.FromDecimal(100.5m)), mondayTrades[0]);
        Assert.Equal(Quantity.FromDecimal(3m), mondayTrades[1].Size);
        Assert.True(response.Days[1].Events.IsEmpty);
        Assert.Equal(Price.FromDecimal(251m), response.Days[2].Events.Span[0].Price);
        Assert.Equal(new DataProvenance(MassiveSource, "massive:v3/trades", _massive.Clock.Now, response.Provenance!.ConnectorVersion), response.Provenance);
    }

    [Fact]
    public async Task Api_key_goes_in_a_header_never_in_an_address()
    {
        _massive.Server.Answer(TradesAddress(Monday, Monday), """{"status":"OK","results":[]}""");

        await FetchAsync<Trade>(AppleTrades, Monday, Monday);

        var request = Assert.Single(_massive.Server.Requests);
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal(ApiKey, request.Headers.Authorization.Parameter);
        Assert.DoesNotContain(ApiKey, request.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Empty_side_of_a_quote_is_undefined_with_no_size()
    {
        var time = At(Monday, 14, 30).Nanoseconds;
        _massive.Server.Answer(
            QuotesAddress(Monday, Monday),
            $$"""
            {"status":"OK","results":[
              {"sip_timestamp":{{time}},"bid_price":249.99,"bid_size":300,"ask_price":250.01,"ask_size":100},
              {"sip_timestamp":{{time + 1}},"bid_price":249.98,"bid_size":10,"ask_exchange":0,"ask_price":0,"ask_size":0}
            ]}
            """);

        var response = await FetchAsync<Quote>(AppleQuotes, Monday, Monday);

        var quotes = response.Days[0].Events.ToArray();
        Assert.Equal(Price.FromDecimal(250.01m), quotes[0].Ask);
        Assert.Equal(Quantity.FromDecimal(300m), quotes[0].BidSize);
        Assert.Equal(Price.Undefined, quotes[1].Ask);
        Assert.Equal(Quantity.Zero, quotes[1].AskSize);
        Assert.Equal(Price.FromDecimal(249.98m), quotes[1].Bid);
    }

    [Fact]
    public async Task Minute_bars_are_asked_as_traded_over_the_whole_run_in_one_call()
    {
        var first = At(Monday, 14, 30);
        _massive.Server.Answer(
            BarsAddress(Monday, Monday.AddDays(4), "1/minute"),
            $$"""
            {"ticker":"AAPL","adjusted":false,"status":"OK","resultsCount":2,"results":[
              {"t":{{first.Nanoseconds / 1_000_000}},"o":250.1,"h":250.5,"l":249.9,"c":250.25,"v":12345.5,"vw":250.2,"n":42},
              {"t":{{(first + TimeSpanNs.FromSeconds(60)).Nanoseconds / 1_000_000}},"o":250.25,"h":250.3,"l":250.0,"c":250.0,"v":800}
            ]}
            """);

        var response = await FetchAsync<Bar>(AppleMinuteBars, Monday, Monday.AddDays(4));

        Assert.Single(_massive.Server.Requests);
        Assert.Equal(5, response.Days.Count);
        var bar = response.Days[0].Events.Span[0];
        Assert.Equal(
            new Bar(Apple, BarPeriod.OneMinute, first, Price.FromDecimal(250.1m), Price.FromDecimal(250.5m), Price.FromDecimal(249.9m), Price.FromDecimal(250.25m), Quantity.FromDecimal(12345.5m)),
            bar);
    }

    [Theory]
    [InlineData(30, "30/second")]
    [InlineData(300, "5/minute")]
    [InlineData(7_200, "2/hour")]
    public async Task Bar_period_is_asked_in_the_largest_whole_unit(int seconds, string range)
    {
        var series = new SeriesKey(Apple, MarketDataType.Bars(new BarPeriod(TimeSpanNs.FromSeconds(seconds))), MassiveSource);
        _massive.Server.Answer(BarsAddress(Monday, Monday, range), """{"status":"OK","resultsCount":0}""");

        var response = await FetchAsync<Bar>(series, Monday, Monday);

        Assert.True(response.IsSuccess, response.Failure?.Message);
    }

    [Fact]
    public async Task Daily_bars_are_not_offered_and_cost_no_call()
    {
        var series = new SeriesKey(Apple, MarketDataType.Bars(BarPeriod.OneDay), MassiveSource);

        var response = await FetchAsync<Bar>(series, Monday, Monday);

        Assert.Equal(ProviderFailureReason.NotCovered, response.Failure!.Reason);
        Assert.Empty(_massive.Server.Requests);
    }

    [Fact]
    public async Task Missing_api_key_is_said_without_calling()
    {
        using var http = new HttpClient(_massive.Server);
        var withoutKey = new MassiveHistoricalDataProvider(
            new MassiveConnection(http, MassiveOptions.FreePlan, new Fakes.DictionarySecretProvider(), _massive.Clock), _massive.Codes);

        var response = await withoutKey.FetchAsync<Trade>(AppleTrades, new DayRange(Monday, Monday), TestContext.Current.CancellationToken);

        Assert.Equal(ProviderFailureReason.Unauthorized, response.Failure!.Reason);
        Assert.Contains("massive.api_key", response.Failure.Message, StringComparison.Ordinal);
        Assert.Empty(_massive.Server.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ProviderFailureReason.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, ProviderFailureReason.NotCovered)]
    [InlineData(HttpStatusCode.TooManyRequests, ProviderFailureReason.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, ProviderFailureReason.Unavailable)]
    public async Task Refusal_of_massive_says_why_with_its_message(HttpStatusCode status, ProviderFailureReason reason)
    {
        _massive.Server.Answer(TradesAddress(Monday, Monday), """{"status":"ERROR","message":"Plan limit"}""", status);

        var response = await FetchAsync<Trade>(AppleTrades, Monday, Monday);

        Assert.Equal(reason, response.Failure!.Reason);
        Assert.Contains("Plan limit", response.Failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Instrument_without_a_ticker_is_not_covered()
    {
        var unknown = new SeriesKey(new Njord.Domain.Instruments.InstrumentId(7), MarketDataType.Trades, MassiveSource);

        var response = await FetchAsync<Trade>(unknown, Monday, Monday);

        Assert.Equal(ProviderFailureReason.NotCovered, response.Failure!.Reason);
        Assert.Empty(_massive.Server.Requests);
    }

    [Fact]
    public async Task Ticker_change_inside_the_run_asks_each_ticker_for_its_days()
    {
        _massive.Codes.SetFrom(Apple, Monday.AddDays(1), "AAPL2");
        _massive.Server.Answer(TradesAddress(Monday, Monday), """{"status":"OK","results":[]}""");
        _massive.Server.Answer(TradesAddress(Monday.AddDays(1), Monday.AddDays(1), "AAPL2"), """{"status":"OK","results":[]}""");

        var response = await FetchAsync<Trade>(AppleTrades, Monday, Monday.AddDays(1));

        Assert.True(response.IsSuccess, response.Failure?.Message);
        Assert.Equal(2, _massive.Server.Requests.Count);
        Assert.Equal(2, response.Days.Count);
    }

    [Fact]
    public async Task Next_page_on_another_server_is_refused_and_gets_no_key()
    {
        _massive.Server.Answer(
            TradesAddress(Monday, Monday),
            """{"status":"OK","next_url":"https://elsewhere.example/v3/trades/AAPL?cursor=x","results":[]}""");

        var response = await FetchAsync<Trade>(AppleTrades, Monday, Monday);

        Assert.Equal(ProviderFailureReason.Unavailable, response.Failure!.Reason);
        Assert.Single(_massive.Server.Requests);
    }

    [Theory]
    [InlineData("""{"status":"OK","results":[{"t":TIME,"o":250,"h":249,"l":251,"c":250,"v":1}]}""")]
    [InlineData("""{"status":"OK","results":[{"o":250,"h":251,"l":249,"c":250,"v":1}]}""")]
    [InlineData("""{"status":"OK","results":{"t":1}}""")]
    [InlineData("""not json""")]
    public async Task Data_that_breaks_the_documentation_is_refused(string body)
    {
        var time = (At(Monday, 14, 30).Nanoseconds / 1_000_000).ToString(CultureInfo.InvariantCulture);
        _massive.Server.Answer(BarsAddress(Monday, Monday, "1/minute"), body.Replace("TIME", time, StringComparison.Ordinal));

        var response = await FetchAsync<Bar>(AppleMinuteBars, Monday, Monday);

        Assert.Equal(ProviderFailureReason.Unavailable, response.Failure!.Reason);
        Assert.Contains("cannot read", response.Failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Event_outside_the_days_asked_is_refused()
    {
        var tuesday = At(Monday.AddDays(1), 14, 30).Nanoseconds;
        _massive.Server.Answer(TradesAddress(Monday, Monday), $$"""{"status":"OK","results":[{"sip_timestamp":{{tuesday}},"price":250,"size":1}]}""");

        var response = await FetchAsync<Trade>(AppleTrades, Monday, Monday);

        Assert.Equal(ProviderFailureReason.Unavailable, response.Failure!.Reason);
    }

    private Task<ProviderResponse<TEvent>> FetchAsync<TEvent>(SeriesKey series, DateOnly first, DateOnly last)
        where TEvent : struct, IMarketDataEvent
        => _massive.Provider.FetchAsync<TEvent>(series, new DayRange(first, last), TestContext.Current.CancellationToken);

    private static string TradesAddress(DateOnly first, DateOnly last, string ticker = "AAPL")
        => TickAddress("trades", first, last, ticker);

    private static string QuotesAddress(DateOnly first, DateOnly last)
        => TickAddress("quotes", first, last, "AAPL");

    private static string TickAddress(string endpoint, DateOnly first, DateOnly last, string ticker)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"v3/{endpoint}/{ticker}?timestamp.gte={StartOf(first).Nanoseconds}&timestamp.lt={StartOf(last.AddDays(1)).Nanoseconds}&order=asc&sort=timestamp&limit=50000");

    private static string BarsAddress(DateOnly first, DateOnly last, string range)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"v2/aggs/ticker/AAPL/range/{range}/{StartOf(first).Nanoseconds / 1_000_000}/{(StartOf(last.AddDays(1)).Nanoseconds / 1_000_000) - 1}?adjusted=false&sort=asc&limit=50000");
}
