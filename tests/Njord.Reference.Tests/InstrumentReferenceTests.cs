using Njord.Domain.Instruments;
using static Njord.Reference.Tests.ReferenceSamples;

namespace Njord.Reference.Tests;

public sealed class InstrumentReferenceTests
{
    private static readonly DateOnly _today = new(2026, 12, 21);

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Symbol_is_resolved_on_its_dates_only()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([Meta(7)]));

        Assert.Equal(new InstrumentId(7), await reference.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), Renaming.AddDays(-1), Cancellation));
        Assert.Null(await reference.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), Renaming, Cancellation));
        Assert.Equal(new InstrumentId(7), await reference.ResolveAsync(NjordSymbol.Parse("EQ:META.US"), _today, Cancellation));
        Assert.Equal("EQ:META.US", (await reference.FindSymbolAsync(new InstrumentId(7), _today, Cancellation))!.Text);
        Assert.Equal("FB", await reference.FindCodeAsync(new InstrumentId(7), Massive, Renaming.AddDays(-1), Cancellation));
        Assert.Null(await reference.FindCodeAsync(new InstrumentId(8), Massive, _today, Cancellation));
    }

    [Fact]
    public async Task Search_finds_codes_first_then_names_each_in_the_order_of_their_symbols()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([
            Entry(1, "S&P 500", "IDX:SPX", AtMassive("I:SPX")),
            Entry(2, "SPDR S&P 500 ETF Trust", "ETF:SPY.US", AtMassive("SPY")),
            Meta(3)]));

        var byCode = await reference.SearchAsync("i:spx", _today, Cancellation);
        var byName = await reference.SearchAsync("S&P 500", _today, Cancellation);
        var oldTicker = await reference.SearchAsync("FB", _today, Cancellation);

        Assert.Equal(["IDX:SPX"], byCode.Select(found => found.Symbol.Text));
        Assert.Equal(["ETF:SPY.US", "IDX:SPX"], byName.Select(found => found.Symbol.Text));
        Assert.Empty(oldTicker);
        Assert.Empty(await reference.SearchAsync("  ", _today, Cancellation));
    }

    [Fact]
    public async Task Registered_instruments_get_dense_identities_and_are_saved()
    {
        var store = new InMemoryReferenceDataStore([Meta(7)]);
        using var reference = new InstrumentReference(store);

        var registered = await reference.RegisterAsync("S&P 500", NjordSymbol.Parse("IDX:SPX"), Listing, [AtMassive("I:SPX")], Cancellation);

        Assert.True(registered.IsDone);
        Assert.Equal(new InstrumentId(8), registered.Instrument);
        Assert.Equal(2, (await store.LoadAsync(Cancellation)).Count);
        Assert.Equal("I:SPX", await reference.FindCodeAsync(new InstrumentId(8), Massive, _today, Cancellation));
    }

    [Fact]
    public async Task Symbol_or_code_of_another_instrument_is_refused()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([Meta(7)]));

        var sameSymbol = await reference.RegisterAsync("Other", NjordSymbol.Parse("EQ:META.US"), _today, [], Cancellation);
        var sameCode = await reference.RegisterAsync("Other", NjordSymbol.Parse("EQ:OTHER.US"), _today, [AtMassive("META")], Cancellation);
        var twoCodes = await reference.RegisterAsync("Other", NjordSymbol.Parse("EQ:OTHER.US"), _today, [AtMassive("A"), AtMassive("B")], Cancellation);

        Assert.False(sameSymbol.IsDone);
        Assert.Contains("#7", sameSymbol.Rejection, StringComparison.Ordinal);
        Assert.False(sameCode.IsDone);
        Assert.False(twoCodes.IsDone);
        Assert.Equal(InstrumentId.None, twoCodes.Instrument);
    }

    [Fact]
    public async Task Old_symbol_can_go_to_a_new_instrument_after_it_was_left()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([Meta(7)]));

        var registered = await reference.RegisterAsync("Another FB", NjordSymbol.Parse("EQ:FB.US"), Renaming, [], Cancellation);

        Assert.True(registered.IsDone);
        Assert.Equal(new InstrumentId(7), await reference.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), Renaming.AddDays(-1), Cancellation));
        Assert.Equal(registered.Instrument, await reference.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), Renaming, Cancellation));
    }

    [Fact]
    public async Task New_ticker_keeps_the_identity_and_its_past()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([Entry(1, "Alphabet", "EQ:GOOG.US", AtMassive("GOOG"))]));

        var renamed = await reference.AddIdentifierAsync(new InstrumentId(1), NjordSymbol.Parse("EQ:GOOGL.US").ToIdentifier(), Renaming, Cancellation);
        var again = await reference.AddIdentifierAsync(new InstrumentId(1), NjordSymbol.Parse("EQ:ABC.US").ToIdentifier(), Listing, Cancellation);
        var unknown = await reference.AddIdentifierAsync(new InstrumentId(9), AtMassive("X"), _today, Cancellation);

        Assert.True(renamed.IsDone);
        Assert.Equal(new InstrumentId(1), await reference.ResolveAsync(NjordSymbol.Parse("EQ:GOOG.US"), Renaming.AddDays(-1), Cancellation));
        Assert.Equal(new InstrumentId(1), await reference.ResolveAsync(NjordSymbol.Parse("EQ:GOOGL.US"), _today, Cancellation));
        Assert.False(again.IsDone);
        Assert.False(unknown.IsDone);
    }

    [Fact]
    public async Task Inconsistent_store_is_reported_when_first_read()
    {
        var store = new InMemoryReferenceDataStore([Entry(1, "Apple Inc.", "EQ:AAPL.US"), Entry(2, "Apple again", "EQ:AAPL.US")]);
        using var reference = new InstrumentReference(store);

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => reference.ResolveAsync(NjordSymbol.Parse("EQ:AAPL.US"), _today, Cancellation));

        Assert.Contains("EQ:AAPL.US", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Same_identity_twice_is_reported()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([Entry(1, "Apple Inc.", "EQ:AAPL.US"), Entry(1, "Microsoft", "EQ:MSFT.US")]));

        await Assert.ThrowsAsync<InvalidDataException>(() => reference.SearchAsync("Apple", _today, Cancellation));
    }
}
