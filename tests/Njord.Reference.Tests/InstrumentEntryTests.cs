using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using static Njord.Reference.Tests.ReferenceSamples;

namespace Njord.Reference.Tests;

public sealed class InstrumentEntryTests
{
    [Fact]
    public void Symbol_and_codes_are_read_on_a_day()
    {
        var meta = Meta(7);

        Assert.Equal("EQ:FB.US", meta.SymbolOn(Renaming.AddDays(-1))!.Text);
        Assert.Equal("EQ:META.US", meta.SymbolOn(Renaming)!.Text);
        Assert.Equal("FB", meta.ValueOn(Massive, Renaming.AddDays(-1)));
        Assert.Equal("META", meta.ValueOn(Massive, Renaming));
        Assert.Null(meta.SymbolOn(Listing.AddDays(-1)));
        Assert.Equal("EQ:META.US", meta.LatestSymbol.Text);
    }

    [Fact]
    public void New_identifier_ends_the_one_it_replaces()
    {
        var entry = Entry(3, "Alphabet", "EQ:GOOG.US");

        var renamed = entry.With(NjordSymbol.Parse("EQ:GOOGL.US").ToIdentifier(), Renaming);

        Assert.Equal("EQ:GOOG.US", renamed.SymbolOn(Renaming.AddDays(-1))!.Text);
        Assert.Equal("EQ:GOOGL.US", renamed.SymbolOn(Renaming)!.Text);
        Assert.Equal(2, renamed.Identifiers.Count);
    }

    [Fact]
    public void Entry_without_a_njord_symbol_is_refused()
    {
        var instrument = new InstrumentId(4);
        var code = new IdentifierMapping(instrument, AtMassive("AAPL"), ValidityPeriod.Since(DayRange.StartOf(Listing)));

        var exception = Assert.Throws<ArgumentException>(() => new InstrumentEntry(instrument, "Apple Inc.", [code]));

        Assert.Contains("no Njord symbol", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_values_of_a_scheme_at_the_same_date_are_refused()
    {
        var instrument = new InstrumentId(5);
        var since = ValidityPeriod.Since(DayRange.StartOf(Listing));

        Assert.Throws<ArgumentException>(() => new InstrumentEntry(instrument, "Apple Inc.", [
            new IdentifierMapping(instrument, NjordSymbol.Parse("EQ:AAPL.US").ToIdentifier(), since),
            new IdentifierMapping(instrument, NjordSymbol.Parse("EQ:APPL.US").ToIdentifier(), since)]));
    }

    [Fact]
    public void Njord_identifier_must_be_a_njord_symbol()
    {
        var instrument = new InstrumentId(6);
        var since = ValidityPeriod.Since(DayRange.StartOf(Listing));

        Assert.Throws<ArgumentException>(() => new InstrumentEntry(instrument, "S&P 500", [
            new IdentifierMapping(instrument, new InstrumentIdentifier(IdentifierScheme.Njord, "SPX"), since)]));
    }

    [Fact]
    public void Identifier_of_another_instrument_is_refused()
    {
        var since = ValidityPeriod.Since(DayRange.StartOf(Listing));

        Assert.Throws<ArgumentException>(() => new InstrumentEntry(new InstrumentId(1), "Apple Inc.", [
            new IdentifierMapping(new InstrumentId(2), NjordSymbol.Parse("EQ:AAPL.US").ToIdentifier(), since)]));
    }
}
