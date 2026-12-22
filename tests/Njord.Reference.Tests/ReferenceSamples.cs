using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference.Tests;

/// <summary>Instruments and identifiers shared by the tests of the reference.</summary>
internal static class ReferenceSamples
{
    public static readonly DateOnly Listing = new(2012, 5, 18);
    public static readonly DateOnly Renaming = new(2022, 6, 9);
    public static readonly IdentifierScheme Massive = IdentifierScheme.ForSource(new DataSource("MASSIVE"));

    /// <summary>Meta Platforms, <c>EQ:FB.US</c> until <see cref="Renaming"/>, then <c>EQ:META.US</c>, with its Massive tickers.</summary>
    public static InstrumentEntry Meta(int id)
    {
        var instrument = new InstrumentId(id);
        var before = new ValidityPeriod(DayRange.StartOf(Listing), DayRange.StartOf(Renaming));
        var after = ValidityPeriod.Since(DayRange.StartOf(Renaming));
        return new InstrumentEntry(instrument, "Meta Platforms", [
            new IdentifierMapping(instrument, NjordSymbol.Parse("EQ:FB.US").ToIdentifier(), before),
            new IdentifierMapping(instrument, NjordSymbol.Parse("EQ:META.US").ToIdentifier(), after),
            new IdentifierMapping(instrument, new InstrumentIdentifier(Massive, "FB"), before),
            new IdentifierMapping(instrument, new InstrumentIdentifier(Massive, "META"), after)]);
    }

    /// <summary>An instrument with <paramref name="symbol"/> since <see cref="Listing"/>, and the codes given.</summary>
    public static InstrumentEntry Entry(int id, string name, string symbol, params InstrumentIdentifier[] codes)
    {
        var instrument = new InstrumentId(id);
        var since = ValidityPeriod.Since(DayRange.StartOf(Listing));
        var mappings = new List<IdentifierMapping> { new(instrument, NjordSymbol.Parse(symbol).ToIdentifier(), since) };
        mappings.AddRange(codes.Select(code => new IdentifierMapping(instrument, code, since)));
        return new InstrumentEntry(instrument, name, mappings);
    }

    /// <summary>A description, as a provider gives it, with <paramref name="symbol"/> and the codes given from <see cref="Listing"/>.</summary>
    public static InstrumentDescription Description(string name, string symbol, params InstrumentIdentifier[] codes)
    {
        var identifiers = new List<DatedIdentifier> { DatedIdentifier.Since(NjordSymbol.Parse(symbol).ToIdentifier(), Listing) };
        identifiers.AddRange(codes.Select(code => DatedIdentifier.Since(code, Listing)));
        return new InstrumentDescription(name, identifiers);
    }

    /// <summary>A code at Massive.</summary>
    public static InstrumentIdentifier AtMassive(string code)
        => new(Massive, code);
}
