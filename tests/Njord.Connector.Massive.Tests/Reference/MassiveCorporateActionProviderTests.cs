using System.Net;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;
using Njord.Reference.CorporateActions;

namespace Njord.Connector.Massive.Tests.Reference;

public sealed class MassiveCorporateActionProviderTests : IDisposable
{
    private const string Splits = "stocks/v1/splits?ticker=AAPL&execution_date.gte=1980-12-12&limit=5000";
    private const string Dividends = "stocks/v1/dividends?ticker=AAPL&ex_dividend_date.gte=1980-12-12&limit=5000";
    private const string Nothing = """{"status":"OK","results":[]}""";

    private static readonly DateOnly _renaming = new(2022, 6, 9);

    private readonly MassiveSamples _samples = new();
    private readonly MassiveCorporateActionProvider _provider;

    public MassiveCorporateActionProviderTests()
    {
        _provider = new MassiveCorporateActionProvider(_samples.Connection);
    }

    public void Dispose()
        => _samples.Dispose();

    [Fact]
    public async Task Splits_and_dividends_are_read_with_their_terms()
    {
        _samples.Server.Answer(Splits, """
            {"status":"OK","results":[
              {"adjustment_type":"forward_split","execution_date":"2020-08-31","split_from":1,"split_to":4,"ticker":"AAPL"},
              {"adjustment_type":"forward_split","execution_date":"2005-02-28","split_from":1,"split_to":1.5,"ticker":"AAPL"},
              {"adjustment_type":"stock_dividend","execution_date":"1990-01-02","split_from":1,"split_to":1.05,"ticker":"AAPL"}]}
            """);
        _samples.Server.Answer(Dividends, """
            {"status":"OK","results":[{"cash_amount":0.26,"currency":"USD","ex_dividend_date":"2025-08-11","pay_date":"2025-08-14","ticker":"AAPL"}]}
            """);

        var lookup = await FetchAsync(Apple());

        Assert.Null(lookup.Failure);
        Assert.Empty(lookup.Warnings);
        Assert.Equal(new ShareRatio(4, 1), Assert.IsType<Split>(lookup.Actions[0]).Ratio);
        Assert.Equal(new ShareRatio(3, 2), Assert.IsType<Split>(lookup.Actions[1]).Ratio);
        Assert.Equal(new ShareRatio(1, 20), Assert.IsType<StockDividend>(lookup.Actions[2]).Ratio);
        var dividend = Assert.IsType<CashDividend>(lookup.Actions[3]);
        Assert.Equal((0.26m, new DateOnly(2025, 8, 11), new DateOnly(2025, 8, 14)), (dividend.AmountPerShare.Amount, dividend.ExDate, dividend.PaymentDate));
    }

    [Fact]
    public async Task Dividends_of_one_day_are_added_up_and_those_unusable_told()
    {
        _samples.Server.Answer(Splits, Nothing);
        _samples.Server.Answer(Dividends, """
            {"status":"OK","results":[
              {"cash_amount":0.5,"currency":"USD","ex_dividend_date":"2024-03-01","pay_date":"2024-03-15"},
              {"cash_amount":10,"currency":"USD","ex_dividend_date":"2024-03-01","pay_date":"2024-02-27"},
              {"cash_amount":1,"currency":"CAD","ex_dividend_date":"2023-03-01"},
              {"cash_amount":0,"currency":"USD","ex_dividend_date":"2022-03-01"}]}
            """);

        var lookup = await FetchAsync(Apple());

        var dividend = Assert.IsType<CashDividend>(Assert.Single(lookup.Actions));
        Assert.Equal((10.5m, new DateOnly(2024, 3, 15)), (dividend.AmountPerShare.Amount, dividend.PaymentDate));
        Assert.Equal(2, lookup.Warnings.Count);
        Assert.Contains("CAD", lookup.Warnings[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Each_former_ticker_is_asked_for_its_days_only()
    {
        _samples.Server.Answer("stocks/v1/splits?ticker=FB&execution_date.gte=2012-05-18&execution_date.lt=2022-06-09&limit=5000", Nothing);
        _samples.Server.Answer("stocks/v1/dividends?ticker=FB&ex_dividend_date.gte=2012-05-18&ex_dividend_date.lt=2022-06-09&limit=5000", Nothing);
        _samples.Server.Answer("stocks/v1/splits?ticker=META&execution_date.gte=2022-06-09&limit=5000", Nothing);
        _samples.Server.Answer("stocks/v1/dividends?ticker=META&ex_dividend_date.gte=2022-06-09&limit=5000", """
            {"status":"OK","results":[{"cash_amount":0.5,"currency":"USD","ex_dividend_date":"2024-02-21","pay_date":"2024-03-26"}]}
            """);
        var listed = new ValidityPeriod(DayRange.StartOf(new DateOnly(2012, 5, 18)), DayRange.StartOf(_renaming));
        var renamed = ValidityPeriod.Since(DayRange.StartOf(_renaming));

        var lookup = await FetchAsync(Entry(("EQ:FB.US", "FB", listed), ("EQ:META.US", "META", renamed)));

        Assert.Null(lookup.Failure);
        Assert.Single(lookup.Actions);
        Assert.Equal(4, _samples.Server.Requests.Count);
    }

    [Fact]
    public async Task Refusal_and_missing_key_are_failures()
    {
        _samples.Server.Answer(Splits, """{"status":"ERROR"}""", HttpStatusCode.Unauthorized);
        var refused = await FetchAsync(Apple());
        _samples.Secrets.Remove("massive.api_key");
        var withoutKey = await FetchAsync(Apple());

        Assert.Equal(ReferenceFailureReason.Unauthorized, refused.Failure!.Reason);
        Assert.Contains("massive.api_key", withoutKey.Failure!.Message, StringComparison.Ordinal);
    }

    private static InstrumentEntry Apple()
        => Entry(("EQ:AAPL.US", "AAPL", ValidityPeriod.Since(DayRange.StartOf(new DateOnly(1980, 12, 12)))));

    private static InstrumentEntry Entry(params (string Symbol, string Ticker, ValidityPeriod Validity)[] names)
    {
        var mappings = new List<IdentifierMapping>();
        foreach (var (symbol, ticker, validity) in names)
        {
            mappings.Add(new IdentifierMapping(MassiveSamples.Apple, NjordSymbol.Parse(symbol).ToIdentifier(), validity));
            mappings.Add(new IdentifierMapping(MassiveSamples.Apple, new InstrumentIdentifier(IdentifierScheme.ForSource(MassiveSamples.MassiveSource), ticker), validity));
        }

        return new InstrumentEntry(MassiveSamples.Apple, "Sample", mappings);
    }

    private Task<CorporateActionLookup> FetchAsync(InstrumentEntry instrument)
        => _provider.FetchAsync(instrument, _samples.Clock.Now, TestContext.Current.CancellationToken);
}
