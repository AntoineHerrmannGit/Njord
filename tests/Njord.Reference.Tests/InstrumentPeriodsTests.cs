using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using static Njord.Reference.Tests.ReferenceSamples;

namespace Njord.Reference.Tests;

public sealed class InstrumentPeriodsTests
{
    private static readonly DateOnly _firstTrading = new(2022, 3, 18);
    private static readonly DateOnly _lastTrading = new(2027, 3, 19);

    [Fact]
    public void Range_across_a_renaming_has_both_symbols_joined_on_that_day()
    {
        var days = new DayRange(new DateOnly(2020, 1, 1), new DateOnly(2026, 12, 22));

        var symbols = InstrumentPeriods.SymbolsOver(Meta(7), days);

        Assert.Equal(
            [new SymbolPeriod(NjordSymbol.Parse("EQ:FB.US"), new DayRange(days.First, Renaming.AddDays(-1))),
             new SymbolPeriod(NjordSymbol.Parse("EQ:META.US"), new DayRange(Renaming, days.Last))],
            symbols);
    }

    [Fact]
    public void Range_within_one_symbol_has_that_symbol_only()
    {
        var days = new DayRange(new DateOnly(2019, 1, 1), new DateOnly(2021, 12, 31));

        var symbol = Assert.Single(InstrumentPeriods.SymbolsOver(Meta(7), days));

        Assert.Equal(new SymbolPeriod(NjordSymbol.Parse("EQ:FB.US"), days), symbol);
    }

    [Fact]
    public void Life_starts_at_the_first_symbol()
    {
        var asked = new DayRange(new DateOnly(2010, 1, 1), new DateOnly(2014, 1, 1));

        Assert.Equal(new DayRange(Listing, asked.Last), InstrumentPeriods.LifeWithin(Meta(7), asked, Massive));
        Assert.Null(InstrumentPeriods.LifeWithin(Meta(7), new DayRange(asked.First, Listing.AddDays(-1)), Massive));
    }

    [Fact]
    public void Life_of_a_future_ends_with_its_code_at_the_provider()
    {
        var future = Future();
        var asked = new DayRange(new DateOnly(2026, 1, 1), new DateOnly(2030, 1, 1));

        Assert.Equal(new DayRange(asked.First, _lastTrading), InstrumentPeriods.LifeWithin(future, asked, Massive));
        Assert.Equal(asked, InstrumentPeriods.LifeWithin(future, asked, IdentifierScheme.ForSource(new DataSource("OTHER"))));
    }

    [Fact]
    public void Days_without_a_code_at_the_provider_stay_in_the_life_of_the_instrument()
    {
        var instrument = new InstrumentId(1);
        var entry = new InstrumentEntry(instrument, "Coded late", [
            new IdentifierMapping(instrument, NjordSymbol.Parse("EQ:LATE.US").ToIdentifier(), ValidityPeriod.Since(DayRange.StartOf(Listing))),
            new IdentifierMapping(instrument, AtMassive("LATE"), ValidityPeriod.Since(DayRange.StartOf(Renaming)))]);
        var asked = new DayRange(Listing, Renaming);

        Assert.Equal(asked, InstrumentPeriods.LifeWithin(entry, asked, Massive));
    }

    private static InstrumentEntry Future()
    {
        var instrument = new InstrumentId(3);
        var start = DayRange.StartOf(_firstTrading);
        return new InstrumentEntry(instrument, "ESH7 Future", [
            new IdentifierMapping(instrument, NjordSymbol.Parse("FUT:ES.2027-03").ToIdentifier(), ValidityPeriod.Since(start)),
            new IdentifierMapping(instrument, AtMassive("ESH7"), new ValidityPeriod(start, DayRange.StartOf(_lastTrading.AddDays(1))))]);
    }
}
