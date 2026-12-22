using Njord.Domain.Instruments;
using static Njord.Reference.Tests.ReferenceSamples;

namespace Njord.Reference.Tests;

public sealed class SymbolLookupTests : IDisposable
{
    private static readonly DateOnly _today = new(2026, 12, 22);

    private readonly InstrumentReference _reference = new(new InMemoryReferenceDataStore([Meta(7)]));

    public void Dispose()
        => _reference.Dispose();

    [Fact]
    public async Task Symbol_designates_its_instrument_on_its_days()
    {
        Assert.Equal(new InstrumentId(7), (await LookUpAsync("EQ:META.US", _today)).Entry!.Id);
        Assert.Equal(new InstrumentId(7), (await LookUpAsync("EQ:FB.US", new DateOnly(2021, 6, 1))).Entry!.Id);
    }

    [Fact]
    public async Task Symbol_never_imported_is_said_to_be_missing()
    {
        var lookup = await LookUpAsync("EQ:MSFT.US", _today);

        Assert.Null(lookup.Entry);
        Assert.Contains("import it first", lookup.Rejection, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Symbol_of_other_days_is_refused_with_these_days()
    {
        var former = await LookUpAsync("EQ:FB.US", _today);
        var later = await LookUpAsync("EQ:META.US", new DateOnly(2021, 6, 1));

        Assert.Contains("only from 2012-05-18 to 2022-06-08", former.Rejection, StringComparison.Ordinal);
        Assert.Contains("only from 2022-06-09 on", later.Rejection, StringComparison.Ordinal);
    }

    private Task<SymbolLookup> LookUpAsync(string symbol, DateOnly day)
        => _reference.LookUpAsync(NjordSymbol.Parse(symbol), day, TestContext.Current.CancellationToken);
}
