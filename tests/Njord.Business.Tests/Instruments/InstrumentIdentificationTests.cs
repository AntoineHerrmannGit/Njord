using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// An instrument keeps one internal identity, while its external identifiers vary by venue and change over time
/// (DATA-09). Mappings are resolved at a date, so research on past data uses the names valid at that time.
/// </summary>
public sealed class InstrumentIdentificationTests
{
    private static readonly Venue _nasdaq = new("XNAS");
    private static readonly Venue _cboe = new("BATS");
    private static readonly Currency _usd = new("USD");
    private static readonly InstrumentIdentifier _metaIsin = new(IdentifierScheme.Isin, "US30303M1027");
    private static readonly Timestamp _tickerChange = At(2022, 6, 9);

    [Fact]
    public void Same_security_on_two_venues_is_two_instruments_sharing_one_isin()
    {
        // Given Meta listed on Nasdaq and on Cboe BZX, both carrying the same ISIN
        var onNasdaq = Listing(new InstrumentId(1), _nasdaq);
        var onCboe = Listing(new InstrumentId(2), _cboe);
        var mappings = new[]
        {
            new IdentifierMapping(onNasdaq.Id, _metaIsin, ValidityPeriod.Since(At(2012, 5, 18))),
            new IdentifierMapping(onCboe.Id, _metaIsin, ValidityPeriod.Since(At(2012, 5, 18))),
            new IdentifierMapping(onNasdaq.Id, Ticker("META", _nasdaq), ValidityPeriod.Since(_tickerChange)),
            new IdentifierMapping(onCboe.Id, Ticker("META", _cboe), ValidityPeriod.Since(_tickerChange)),
        };

        // When the ISIN alone, then the ticker on a venue, is looked up today
        var byIsin = Resolve(mappings, _metaIsin, At(2026, 12, 21));
        var byNasdaqTicker = Resolve(mappings, Ticker("META", _nasdaq), At(2026, 12, 21));

        // Then the ISIN designates both listings, and only the venue ticker designates one instrument
        Assert.Equal([onNasdaq.Id, onCboe.Id], byIsin);
        Assert.Equal([onNasdaq.Id], byNasdaqTicker);
    }

    [Fact]
    public void Ticker_change_keeps_the_instrument_identity()
    {
        // Given the Nasdaq listing of Meta, traded as FB until 9 June 2022, then as META
        var meta = new InstrumentId(1);
        var fb = new InstrumentIdentifier(IdentifierScheme.Ticker, "FB", _nasdaq);
        var metaTicker = new InstrumentIdentifier(IdentifierScheme.Ticker, "META", _nasdaq);
        var mappings = new[]
        {
            new IdentifierMapping(meta, fb, ValidityPeriod.Since(At(2012, 5, 18))).EndAt(_tickerChange),
            new IdentifierMapping(meta, metaTicker, ValidityPeriod.Since(_tickerChange)),
        };

        // When each ticker is looked up in 2020 and in 2023
        // Then each designates the same instrument while it was in use, and nothing otherwise
        Assert.Equal([meta], Resolve(mappings, fb, At(2020, 1, 2)));
        Assert.Empty(Resolve(mappings, fb, At(2023, 1, 3)));
        Assert.Empty(Resolve(mappings, metaTicker, At(2020, 1, 2)));
        Assert.Equal([meta], Resolve(mappings, metaTicker, At(2023, 1, 3)));
    }

    [Fact]
    public void Malformed_identifier_from_a_vendor_is_rejected_at_the_boundary()
    {
        // Given a vendor file carrying an ISIN with a wrong check digit
        const string vendorIsin = "US0378331006";

        // When the identifier is read
        var accepted = InstrumentIdentifier.TryCreate(IdentifierScheme.Isin, vendorIsin, null, out var identifier);

        // Then it is refused before reaching the reference data
        Assert.False(accepted);
        Assert.Null(identifier);
    }

    [Fact]
    public void Ticker_without_venue_is_refused_because_it_is_ambiguous()
    {
        // Given a ticker received without its venue
        // When the identifier is read
        var accepted = InstrumentIdentifier.TryCreate(IdentifierScheme.Ticker, "META", null, out _);

        // Then it is refused: the same ticker can designate different instruments on different venues
        Assert.False(accepted);
    }

    private static Instrument Listing(InstrumentId id, Venue venue)
        => new(
            id,
            "Meta Platforms Inc. class A",
            venue,
            _usd,
            QuoteConvention.Price,
            ValidityPeriod.Since(At(2012, 5, 18)),
            new TradingRules(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), 1m),
            new EquityTerms(EquityKind.CommonStock));

    private static InstrumentId[] Resolve(IEnumerable<IdentifierMapping> mappings, InstrumentIdentifier identifier, Timestamp asOf)
        => mappings
            .Where(mapping => mapping.Identifier == identifier && mapping.AppliesAt(asOf))
            .Select(mapping => mapping.Instrument)
            .ToArray();

    private static InstrumentIdentifier Ticker(string symbol, Venue venue)
        => new(IdentifierScheme.Ticker, symbol, venue);

    private static Timestamp At(int year, int month, int day)
        => Timestamp.FromDateTime(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc));
}
