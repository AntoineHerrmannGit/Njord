using System.Net;
using Njord.Domain.Instruments;
using Njord.Reference;
using static Njord.Connector.Massive.Tests.MassiveSamples;

namespace Njord.Connector.Massive.Tests.Reference;

public sealed class MassiveReferenceDataProviderTests : IDisposable
{
    private static readonly DateOnly _today = new(2026, 12, 22);
    private static readonly IdentifierScheme _massive = IdentifierScheme.ForSource(MassiveSource);

    private readonly MassiveSamples _samples = new();
    private readonly MassiveReferenceDataProvider _provider;

    public MassiveReferenceDataProviderTests()
    {
        _provider = new MassiveReferenceDataProvider(_samples.Connection);
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
        => _samples.Dispose();

    #region Shares and funds

    [Fact]
    public async Task Share_comes_with_its_ticker_history_and_its_figi()
    {
        _samples.Server.Answer("v3/reference/tickers/META?date=2026-12-22", """
            {"status":"OK","results":{"ticker":"META","name":"Meta Platforms, Inc.","market":"stocks","locale":"us","type":"CS",
             "composite_figi":"BBG000B9XRY4","list_date":"2012-05-18"}}
            """);
        _samples.Server.Answer("vX/reference/tickers/BBG000B9XRY4/events?types=ticker_change", """
            {"status":"OK","results":{"name":"Meta Platforms","events":[
              {"type":"ticker_change","date":"2022-06-09","ticker_change":{"ticker":"META"}},
              {"type":"ticker_change","date":"2012-05-18","ticker_change":{"ticker":"FB"}}]}}
            """);

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("EQ:META.US"), _today, Cancellation);

        var meta = Assert.Single(lookup.Descriptions);
        Assert.Equal("Meta Platforms, Inc.", meta.Name);
        Assert.Contains(new DatedIdentifier(NjordSymbol.Parse("EQ:FB.US").ToIdentifier(), new DateOnly(2012, 5, 18), new DateOnly(2022, 6, 9)), meta.Identifiers);
        Assert.Contains(new DatedIdentifier(NjordSymbol.Parse("EQ:META.US").ToIdentifier(), new DateOnly(2022, 6, 9), null), meta.Identifiers);
        Assert.Contains(new DatedIdentifier(new InstrumentIdentifier(_massive, "FB"), new DateOnly(2012, 5, 18), new DateOnly(2022, 6, 9)), meta.Identifiers);
        Assert.Contains(new DatedIdentifier(new InstrumentIdentifier(IdentifierScheme.Figi, "BBG000B9XRY4"), new DateOnly(2012, 5, 18), null), meta.Identifiers);
        Assert.Empty(lookup.Warnings);
        Assert.All(_samples.Server.Requests, request => Assert.Equal(ApiKey, request.Headers.Authorization!.Parameter));
    }

    [Fact]
    public async Task Without_its_history_the_current_ticker_is_described_from_its_listing_day_with_a_warning()
    {
        _samples.Server.Answer("v3/reference/tickers/BRK.B?date=2026-12-22", """
            {"status":"OK","results":{"ticker":"BRK.B","name":"Berkshire Hathaway Inc. Class B","market":"stocks","locale":"us","type":"CS","list_date":"1996-05-09"}}
            """);

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("EQ:BRK-B.US"), _today, Cancellation);

        var berkshire = Assert.Single(lookup.Descriptions);
        Assert.Equal(
            [DatedIdentifier.Since(NjordSymbol.Parse("EQ:BRK-B.US").ToIdentifier(), new DateOnly(1996, 5, 9)), DatedIdentifier.Since(new InstrumentIdentifier(_massive, "BRK.B"), new DateOnly(1996, 5, 9))],
            berkshire.Identifiers);
        Assert.Contains("no ticker history", Assert.Single(lookup.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ticker_history_that_contradicts_the_current_ticker_is_left_out_with_a_warning()
    {
        _samples.Server.Answer("v3/reference/tickers/BRK.B?date=2026-12-22", """
            {"status":"OK","results":{"ticker":"BRK.B","name":"BERKSHIRE HATHAWAY Class B","market":"stocks","locale":"us","type":"CS","composite_figi":"BBG000DWG505"}}
            """);
        _samples.Server.Answer("vX/reference/tickers/BBG000DWG505/events?types=ticker_change", """
            {"status":"OK","results":{"name":"BERKSHIRE HATHAWAY Class B","events":[{"type":"ticker_change","date":"2010-01-22","ticker_change":{"ticker":"BRK"}}]}}
            """);

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("EQ:BRK-B.US"), _today, Cancellation);

        var berkshire = Assert.Single(lookup.Descriptions);
        Assert.Contains(DatedIdentifier.Always(NjordSymbol.Parse("EQ:BRK-B.US").ToIdentifier()), berkshire.Identifiers);
        Assert.Contains(DatedIdentifier.Always(new InstrumentIdentifier(_massive, "BRK.B")), berkshire.Identifiers);
        Assert.DoesNotContain(berkshire.Identifiers, identifier => identifier.Identifier.Value == "EQ:BRK.US");
        Assert.Contains("'BRK'", Assert.Single(lookup.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Former_ticker_asked_on_a_day_it_was_in_force_keeps_the_whole_history()
    {
        var day = new DateOnly(2020, 1, 2);
        _samples.Server.Answer("v3/reference/tickers/FB?date=2020-01-02", """
            {"status":"OK","results":{"ticker":"FB","name":"Facebook","market":"stocks","locale":"us","type":"CS","composite_figi":"BBG000MM2P62"}}
            """);
        _samples.Server.Answer("vX/reference/tickers/BBG000MM2P62/events?types=ticker_change", """
            {"status":"OK","results":{"name":"Meta Platforms","events":[
              {"type":"ticker_change","date":"2022-06-09","ticker_change":{"ticker":"META"}},
              {"type":"ticker_change","date":"2012-05-18","ticker_change":{"ticker":"FB"}}]}}
            """);

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("EQ:FB.US"), day, Cancellation);

        Assert.Empty(lookup.Warnings);
        Assert.Contains(Assert.Single(lookup.Descriptions).Identifiers, identifier => identifier.Identifier.Value == "EQ:META.US");
    }

    [Fact]
    public async Task Fund_asked_as_a_share_is_refused_with_its_symbol()
    {
        _samples.Server.Answer("v3/reference/tickers/SPY?date=2026-12-22", """
            {"status":"OK","results":{"ticker":"SPY","name":"SPDR S&P 500 ETF Trust","market":"stocks","locale":"us","type":"ETF"}}
            """);

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("EQ:SPY.US"), _today, Cancellation);

        Assert.Equal(ReferenceFailureReason.NotFound, lookup.Failure!.Reason);
        Assert.Contains("ETF:SPY.US", lookup.Failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Share_outside_the_united_states_is_refused_without_calling()
    {
        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("EQ:MC.FR"), _today, Cancellation);

        Assert.Equal(ReferenceFailureReason.NotCovered, lookup.Failure!.Reason);
        Assert.Empty(_samples.Server.Requests);
    }

    #endregion

    #region Indices and currencies

    [Theory]
    [InlineData("IDX:SPX", "v3/reference/tickers?ticker=I%3ASPX&market=indices", "I:SPX", "S&P 500")]
    [InlineData("FX:EURUSD", "v3/reference/tickers?ticker=C%3AEURUSD&market=fx", "C:EURUSD", "Euro - United States Dollar")]
    public async Task Index_and_currency_pair_are_described_by_their_prefixed_ticker(string symbol, string address, string ticker, string name)
    {
        _samples.Server.Answer(address, $$"""{"status":"OK","results":[{"ticker":"{{ticker}}","name":"{{name}}","market":"x"}]}""");

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse(symbol), _today, Cancellation);

        var described = Assert.Single(lookup.Descriptions);
        Assert.Equal(name, described.Name);
        Assert.Equal([DatedIdentifier.Always(NjordSymbol.Parse(symbol).ToIdentifier()), DatedIdentifier.Always(new InstrumentIdentifier(_massive, ticker))], described.Identifiers);
    }

    [Fact]
    public async Task Unknown_index_is_not_found()
    {
        _samples.Server.Answer("v3/reference/tickers?ticker=I%3AXYZ&market=indices", """{"status":"OK","results":[]}""");

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("IDX:XYZ"), _today, Cancellation);

        Assert.Equal(ReferenceFailureReason.NotFound, lookup.Failure!.Reason);
    }

    #endregion

    #region Futures

    [Fact]
    public async Task Future_is_found_by_its_ticker_around_its_contract_month_in_one_call()
    {
        _samples.Server.Answer("futures/v1/contracts?ticker=ESZ6&last_trade_date.gte=2026-09-01&last_trade_date.lte=2027-01-31&sort=date.desc&limit=1", """
            {"status":"OK","next_url":"https://api.massive.com/futures/v1/contracts?cursor=day-before","results":[{"ticker":"ESZ6","product_code":"ES","name":"ESZ6 Future","type":"single","first_trade_date":"2021-09-17","last_trade_date":"2026-12-18"}]}
            """);

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("FUT:ES.2026-12"), _today, Cancellation);

        var future = Assert.Single(lookup.Descriptions);
        Assert.Single(_samples.Server.Requests);
        Assert.Equal("ESZ6 Future", future.Name);
        Assert.Equal(
            [DatedIdentifier.Since(NjordSymbol.Parse("FUT:ES.2026-12").ToIdentifier(), new DateOnly(2021, 9, 17)),
             new DatedIdentifier(new InstrumentIdentifier(_massive, "ESZ6"), new DateOnly(2021, 9, 17), new DateOnly(2026, 12, 19))],
            future.Identifiers);
    }

    [Fact]
    public async Task Every_future_of_a_product_is_read_page_after_page()
    {
        _samples.Server.Answer("futures/v1/contracts?product_code=ES&type=single&date.gte=2026-12-18&date.lte=2026-12-22&sort=date.desc&limit=1000", """
            {"status":"OK","next_url":"https://api.massive.com/futures/v1/contracts?cursor=page2","results":[
             {"ticker":"ESH7","product_code":"ES","name":"ESH7 Future","type":"single","first_trade_date":"2022-03-18","last_trade_date":"2027-03-19"}]}
            """);
        _samples.Server.Answer("futures/v1/contracts?cursor=page2", """
            {"status":"OK","results":[
             {"ticker":"ESM7","product_code":"ES","name":"ESM7 Future","type":"single","last_trade_date":"2027-06-18"},
             {"ticker":"ESH7","product_code":"ES","name":"ESH7 the day before","type":"single","first_trade_date":"2022-03-18","last_trade_date":"2027-03-19"},
             {"ticker":"ES-WEIRD","product_code":"ES","name":"?","type":"single","last_trade_date":"2027-06-18"}]}
            """);

        var lookup = await _provider.DescribeChainAsync(NjordChain.Parse("FUT:ES"), _today, Cancellation);

        Assert.Equal(["ESH7 Future", "ESM7 Future"], lookup.Descriptions.Select(description => description.Name));
        Assert.Equal(DatedIdentifier.EarliestDay, lookup.Descriptions[1].Identifiers[0].From);
        Assert.Contains("ES-WEIRD", Assert.Single(lookup.Warnings), StringComparison.Ordinal);
    }

    #endregion

    #region Options

    [Fact]
    public async Task Expired_option_is_asked_as_of_its_expiry()
    {
        _samples.Server.Answer("v3/reference/options/contracts/O%3ASPXW261218C06000000?as_of=2026-12-18", """
            {"status":"OK","results":{"ticker":"O:SPXW261218C06000000","underlying_ticker":"SPX","cfi":"OCEICS","contract_type":"call","exercise_style":"european",
             "expiration_date":"2026-12-18","strike_price":6000}}
            """);

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("OPT:SPXW.2026-12-18.C.6000"), _today, Cancellation);

        var option = Assert.Single(lookup.Descriptions);
        Assert.Equal("SPXW 2026-12-18 call 6000", option.Name);
        Assert.Equal(
            [DatedIdentifier.Always(NjordSymbol.Parse("OPT:SPXW.2026-12-18.C.6000").ToIdentifier()), DatedIdentifier.Always(new InstrumentIdentifier(_massive, "O:SPXW261218C06000000"))],
            option.Identifiers);
    }

    [Fact]
    public async Task Chain_of_a_root_keeps_the_options_of_that_root_only()
    {
        _samples.Server.Answer("v3/reference/options/contracts?underlying_ticker=AAPL&as_of=2026-12-22&limit=1000", """
            {"status":"OK","results":[
             {"ticker":"O:AAPL261218P00252500","underlying_ticker":"AAPL","cfi":"OPASPS","contract_type":"put","expiration_date":"2026-12-18","strike_price":252.5},
             {"ticker":"O:AAPL1261218C00250000","underlying_ticker":"AAPL","contract_type":"call","expiration_date":"2026-12-18","strike_price":250},
             {"ticker":"O:AAPL261218X00250000","underlying_ticker":"AAPL","contract_type":"other","expiration_date":"2026-12-18","strike_price":250}]}
            """);

        var lookup = await _provider.DescribeChainAsync(NjordChain.Parse("OPT:AAPL.US"), _today, Cancellation);

        var put = Assert.Single(lookup.Descriptions);
        Assert.Equal("OPT:AAPL.US.2026-12-18.P.252.5", put.Identifiers[0].Identifier.Value);
        Assert.Contains("'other'", Assert.Single(lookup.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Weekly_index_options_are_asked_on_their_index_and_told_from_share_options()
    {
        _samples.Server.Answer("v3/reference/options/contracts?underlying_ticker=SPX&as_of=2026-12-22&limit=1000", """
            {"status":"OK","results":[
             {"ticker":"O:SPXW261218C06000000","underlying_ticker":"SPX","cfi":"OCEICS","contract_type":"call","expiration_date":"2026-12-18","strike_price":6000},
             {"ticker":"O:SPXW261218C06100000","underlying_ticker":"SPX","cfi":"OCASPS","contract_type":"call","expiration_date":"2026-12-18","strike_price":6100},
             {"ticker":"O:SPX261218C06000000","underlying_ticker":"SPX","cfi":"OCEICS","contract_type":"call","expiration_date":"2026-12-18","strike_price":6000}]}
            """);

        var lookup = await _provider.DescribeChainAsync(NjordChain.Parse("OPT:SPXW"), _today, Cancellation);

        Assert.Equal("OPT:SPXW.2026-12-18.C.6000", Assert.Single(lookup.Descriptions).Identifiers[0].Identifier.Value);
    }

    #endregion

    #region Failures

    [Fact]
    public async Task Missing_api_key_is_said_without_calling()
    {
        _samples.Secrets.Remove("massive.api_key");

        var lookup = await _provider.DescribeChainAsync(NjordChain.Parse("FUT:ES"), _today, Cancellation);

        Assert.Equal(ReferenceFailureReason.Unauthorized, lookup.Failure!.Reason);
        Assert.Contains("massive.api_key", lookup.Failure.Message, StringComparison.Ordinal);
        Assert.Empty(_samples.Server.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, ReferenceFailureReason.NotCovered)]
    [InlineData(HttpStatusCode.Unauthorized, ReferenceFailureReason.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError, ReferenceFailureReason.Unavailable)]
    public async Task Refusal_of_massive_is_told(HttpStatusCode status, ReferenceFailureReason reason)
    {
        _samples.Server.Answer("futures/v1/contracts?product_code=ES&type=single&date.gte=2026-12-18&date.lte=2026-12-22&sort=date.desc&limit=1000", """{"status":"ERROR"}""", status);

        var lookup = await _provider.DescribeChainAsync(NjordChain.Parse("FUT:ES"), _today, Cancellation);

        Assert.Equal(reason, lookup.Failure!.Reason);
    }

    [Fact]
    public async Task Answer_that_breaks_the_documentation_is_unavailable()
    {
        _samples.Server.Answer("v3/reference/tickers/AAPL?date=2026-12-22", """{"status":"OK","results":[]}""");

        var lookup = await _provider.DescribeAsync(NjordSymbol.Parse("EQ:AAPL.US"), _today, Cancellation);

        Assert.Equal(ReferenceFailureReason.Unavailable, lookup.Failure!.Reason);
    }

    #endregion
}
