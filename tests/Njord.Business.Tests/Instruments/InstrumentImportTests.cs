using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Host;
using Njord.Reference;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// The desk imports its instruments from Massive by their Njord symbols, one at a time or a whole family: each comes with
/// its code at Massive, and a share with its former tickers. What the desk entered by hand is completed, never replaced.
/// </summary>
public sealed class InstrumentImportTests : IDisposable
{
    private static readonly DateOnly _today = new(2026, 12, 22);
    private static readonly DataSource _massive = new("MASSIVE");

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-import-").FullName;
    private readonly MassiveReferenceStub _stub = new();
    private readonly HttpClient _http;

    public InstrumentImportTests()
    {
        _http = new HttpClient(_stub);
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Renamed_share_imported_by_its_current_symbol_is_also_found_under_its_former_one()
    {
        // Given Meta at Massive, listed as FB in 2012 and renamed META in June 2022
        _stub.Publish("v3/reference/tickers/META?date=2026-12-22", """
            {"status":"OK","results":{"ticker":"META","name":"Meta Platforms, Inc.","market":"stocks","locale":"us","type":"CS","composite_figi":"BBG000B9XRY4","list_date":"2012-05-18"}}
            """);
        _stub.Publish("vX/reference/tickers/BBG000B9XRY4/events?types=ticker_change", """
            {"status":"OK","results":{"events":[{"type":"ticker_change","date":"2012-05-18","ticker_change":{"ticker":"FB"}},
                                                {"type":"ticker_change","date":"2022-06-09","ticker_change":{"ticker":"META"}}]}}
            """);

        // When the desk imports EQ:META.US, and the Host restarts
        var report = await ImportAsync("EQ:META.US");
        using var restarted = BuildHost();
        var resolver = restarted.Services.GetRequiredService<IInstrumentResolver>();

        // Then EQ:FB.US in 2021 is the same instrument, whose ticker at Massive was FB then
        var meta = Assert.Single(report.Instruments);
        Assert.Equal(ImportOutcome.Imported, meta.Outcome);
        Assert.Equal(meta.Instrument, await resolver.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), new DateOnly(2021, 6, 1), Cancellation));
        Assert.Equal("FB", await resolver.FindCodeAsync(meta.Instrument, IdentifierScheme.ForSource(_massive), new DateOnly(2021, 6, 1), Cancellation));
        Assert.Equal("META", await resolver.FindCodeAsync(meta.Instrument, IdentifierScheme.ForSource(_massive), _today, Cancellation));
    }

    [Fact]
    public async Task Index_entered_by_hand_is_completed_with_its_code_at_massive()
    {
        // Given the S&P 500 entered by hand in the reference, without its code at Massive
        var folder = Path.Combine(_folder, "data", "reference");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "index.json"), """
            { "instruments": [ { "id": 5, "name": "S&P 500 (desk)", "identifiers": [ { "scheme": "NJORD", "value": "IDX:SPX", "from": "1957-03-04" } ] } ] }
            """, Cancellation);
        _stub.Publish("v3/reference/tickers?ticker=I%3ASPX&market=indices", """{"status":"OK","results":[{"ticker":"I:SPX","name":"S&P 500","market":"indices"}]}""");

        // When the desk imports IDX:SPX
        var report = await ImportAsync("IDX:SPX");

        // Then the instrument keeps its identity and its name, and gains its code at Massive
        var index = Assert.Single(report.Instruments);
        Assert.Equal(ImportOutcome.Completed, index.Outcome);
        Assert.Equal(new InstrumentId(5), index.Instrument);
        using var host = BuildHost();
        var entry = await host.Services.GetRequiredService<InstrumentReference>().FindEntryAsync(new InstrumentId(5), Cancellation);
        Assert.Equal("S&P 500 (desk)", entry!.Name);
        Assert.Equal("I:SPX", entry.ValueOn(IdentifierScheme.ForSource(_massive), _today));
    }

    [Fact]
    public async Task Every_future_of_a_product_is_imported_at_once_and_again_changes_nothing()
    {
        // Given the E-mini S&P 500 futures listed by Massive
        _stub.Publish("futures/v1/contracts?product_code=ES&type=single&date.gte=2026-12-18&date.lte=2026-12-22&sort=date.desc&limit=1000", """
            {"status":"OK","results":[
             {"ticker":"ESH7","product_code":"ES","name":"ESH7 Future","type":"single","first_trade_date":"2022-03-18","last_trade_date":"2027-03-19"},
             {"ticker":"ESM7","product_code":"ES","name":"ESM7 Future","type":"single","first_trade_date":"2022-06-17","last_trade_date":"2027-06-18"}]}
            """);

        // When the desk imports the family FUT:ES twice
        var first = await ImportAsync("FUT:ES");
        var second = await ImportAsync("FUT:ES");

        // Then each contract has its Njord symbol with the year written whole, and the second import changes nothing
        Assert.Equal(["FUT:ES.2027-03", "FUT:ES.2027-06"], first.Instruments.Select(instrument => instrument.Symbol));
        Assert.All(first.Instruments, instrument => Assert.Equal(ImportOutcome.Imported, instrument.Outcome));
        Assert.All(second.Instruments, instrument => Assert.Equal(ImportOutcome.AlreadyKnown, instrument.Outcome));
        Assert.True(File.Exists(Path.Combine(_folder, "data", "reference", "future.json")));
    }

    [Fact]
    public async Task New_index_option_root_is_imported_once_added_to_the_configuration()
    {
        // Given options of a root the configuration does not know yet, written on the S&P 500
        _stub.Publish("v3/reference/options/contracts?underlying_ticker=SPX&as_of=2026-12-22&limit=1000", """
            {"status":"OK","results":[{"ticker":"O:SPXZ270115C06000000","underlying_ticker":"SPX","cfi":"OCEICS","contract_type":"call","expiration_date":"2027-01-15","strike_price":6000}]}
            """);
        var before = await ImportAsync("OPT:SPXZ");

        // When the desk adds the root to the configuration
        var after = await ImportAsync("OPT:SPXZ", new KeyValuePair<string, string?>("Njord:Plugins:massive:IndexOptionRoots:SPXZ", "SPX"));

        // Then its options are imported, without a new version of Njord
        Assert.NotNull(before.Failure);
        Assert.Equal("OPT:SPXZ.2027-01-15.C.6000", Assert.Single(after.Instruments).Symbol);
    }

    private async Task<ImportReport> ImportAsync(string request, params KeyValuePair<string, string?>[] settings)
    {
        using var host = BuildHost(settings);
        var (import, today) = HostComposition.ImportOf(host);
        Assert.Equal(_today, today);
        return await import.ImportAsync(request, _massive, today, Cancellation);
    }

    private IHost BuildHost(params KeyValuePair<string, string?>[] settings)
    {
        var secrets = Path.Combine(_folder, "secrets.json");
        File.WriteAllText(secrets, $$"""{ "massive.api_key": "{{MassiveReferenceStub.ApiKey}}" }""");
        var builder = HostComposition.CreateBuilder([], [
            new KeyValuePair<string, string?>("Njord:Data:Folder", Path.Combine(_folder, "data")),
            new KeyValuePair<string, string?>("Njord:Data:SecretsFile", secrets),
            .. settings]);
        builder.Services.AddSingleton<IClock>(new ReplayClock(DayRange.StartOf(_today) + TimeSpanNs.FromSeconds(9 * 3_600)));
        builder.Services.AddSingleton(_http);
        return builder.Build();
    }
}
