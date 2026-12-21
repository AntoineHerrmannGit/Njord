using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Host;
using Njord.Reference;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// The desk names each instrument by a Njord symbol that means something to its users, such as <c>IDX:SPX</c> for the
/// S&amp;P 500, whatever the providers call it; a symbol may change over time, the instrument and its history do not.
/// The reference lives in the data folder of the Host and survives its restarts.
/// </summary>
public sealed class InstrumentReferenceTests : IDisposable
{
    private static readonly DateOnly _listing = new(2012, 5, 18);
    private static readonly DateOnly _renaming = new(2022, 6, 9);
    private static readonly DateOnly _today = new(2026, 12, 21);
    private static readonly IdentifierScheme _massive = IdentifierScheme.ForSource(new DataSource("MASSIVE"));

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-reference-").FullName;

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Renamed_company_is_the_same_instrument_under_its_old_and_new_symbols()
    {
        // Given Facebook registered on the desk in 2012, renamed Meta in June 2022, here and at Massive
        InstrumentId registered;
        using (var host = BuildHost())
        {
            var reference = host.Services.GetRequiredService<InstrumentReference>();
            var registration = await reference.RegisterAsync("Meta Platforms", NjordSymbol.Parse("EQ:FB.US"), _listing, [new InstrumentIdentifier(_massive, "FB")], Cancellation);
            registered = registration.Instrument;
            await reference.AddIdentifierAsync(registered, NjordSymbol.Parse("EQ:META.US").ToIdentifier(), _renaming, Cancellation);
            await reference.AddIdentifierAsync(registered, new InstrumentIdentifier(_massive, "META"), _renaming, Cancellation);
        }

        // When the Host restarts and a researcher looks for the company in 2021 and today
        using var restarted = BuildHost();
        var resolver = restarted.Services.GetRequiredService<IInstrumentResolver>();
        var in2021 = await resolver.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), new DateOnly(2021, 6, 1), Cancellation);
        var now = await resolver.ResolveAsync(NjordSymbol.Parse("EQ:META.US"), _today, Cancellation);

        // Then both symbols designate the same instrument, whose ticker at Massive follows the renaming
        Assert.Equal(registered, in2021);
        Assert.Equal(registered, now);
        Assert.Null(await resolver.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), _today, Cancellation));
        Assert.Equal("FB", await resolver.FindCodeAsync(registered, _massive, new DateOnly(2021, 6, 1), Cancellation));
        Assert.Equal("META", await resolver.FindCodeAsync(registered, _massive, _today, Cancellation));
    }

    [Fact]
    public async Task Index_found_by_the_code_of_a_provider_is_told_by_its_njord_symbol_and_not_mixed_with_its_fund()
    {
        // Given the S&P 500 index, I:SPX at Massive, and the SPDR fund that tracks it, SPY at Massive
        using var host = BuildHost();
        var reference = host.Services.GetRequiredService<InstrumentReference>();
        await reference.RegisterAsync("S&P 500", NjordSymbol.Parse("IDX:SPX"), new DateOnly(1957, 3, 4), [new InstrumentIdentifier(_massive, "I:SPX")], Cancellation);
        await reference.RegisterAsync("SPDR S&P 500 ETF Trust", NjordSymbol.Parse("ETF:SPY.US"), new DateOnly(1993, 1, 22), [new InstrumentIdentifier(_massive, "SPY")], Cancellation);

        // When a researcher searches for the code of Massive, then for the name
        var byCode = await reference.SearchAsync("I:SPX", _today, Cancellation);
        var byName = await reference.SearchAsync("s&p 500", _today, Cancellation);

        // Then the code finds the index alone, and the name finds both, each with its own symbol
        Assert.Equal(["IDX:SPX"], byCode.Select(found => found.Symbol.Text));
        Assert.Equal(["ETF:SPY.US", "IDX:SPX"], byName.Select(found => found.Symbol.Text));
        Assert.True(File.Exists(Path.Combine(_folder, "data", "reference", "index.json")));
        Assert.True(File.Exists(Path.Combine(_folder, "data", "reference", "etf.json")));
    }

    [Fact]
    public async Task Symbol_already_given_to_another_instrument_is_refused_with_the_reason()
    {
        // Given Apple on the desk
        using var host = BuildHost();
        var reference = host.Services.GetRequiredService<InstrumentReference>();
        await reference.RegisterAsync("Apple Inc.", NjordSymbol.Parse("EQ:AAPL.US"), new DateOnly(1980, 12, 12), [], Cancellation);

        // When someone registers another instrument under the same symbol
        var duplicate = await reference.RegisterAsync("Not Apple", NjordSymbol.Parse("EQ:AAPL.US"), _today, [], Cancellation);

        // Then it is refused, naming the instrument that holds the symbol
        Assert.False(duplicate.IsDone);
        Assert.Contains("Apple Inc.", duplicate.Rejection, StringComparison.Ordinal);
    }

    private IHost BuildHost()
    {
        return HostComposition.CreateBuilder([], [
            new KeyValuePair<string, string?>("Njord:Data:Folder", Path.Combine(_folder, "data")),
            new KeyValuePair<string, string?>("Njord:Data:SecretsFile", Path.Combine(_folder, "secrets.json"))]).Build();
    }
}
