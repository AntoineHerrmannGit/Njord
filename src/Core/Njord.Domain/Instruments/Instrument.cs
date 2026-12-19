using Njord.Domain.Instruments.Terms;
using Njord.Domain.Time;

namespace Njord.Domain.Instruments;

/// <summary>
/// A tradable instrument as the business sees it: one security or standard product, on one venue, in one currency,
/// with its internal identity, its trading rules and its asset-class terms. External identifiers are not held here but
/// in <see cref="IdentifierMapping"/>. Used outside the hot path (reference data, user interface, research); the hot
/// path only sees <see cref="InstrumentId"/> and a compact projection.
/// </summary>
public sealed record Instrument
{
    /// <summary>Creates an instrument.</summary>
    /// <exception cref="ArgumentException">A field is unassigned, undefined or blank, or the definition is inconsistent.</exception>
    public Instrument(
        InstrumentId id,
        string name,
        Venue venue,
        Currency currency,
        QuoteConvention quotation,
        ValidityPeriod listing,
        TradingRules? trading,
        InstrumentTerms terms)
    {
        if (!venue.IsDefined)
        {
            throw new ArgumentException("An instrument needs a venue.", nameof(venue));
        }

        if (!currency.IsDefined)
        {
            throw new ArgumentException("An instrument needs a currency.", nameof(currency));
        }

        Id = Guard.Assigned(id);
        Name = Guard.NotBlank(name);
        Venue = venue;
        Currency = currency;
        Quotation = Guard.Defined(quotation);
        Listing = listing;
        Trading = trading;
        Terms = Guard.NotNull(terms);

        var inconsistency = InstrumentConsistency.FindError(id, currency, quotation, trading, terms);
        if (inconsistency is not null)
        {
            throw new ArgumentException(inconsistency, nameof(terms));
        }
    }

    /// <summary>Internal identity, which never changes.</summary>
    public InstrumentId Id { get; }

    /// <summary>Descriptive name, e.g. <c>Apple Inc. common stock</c>.</summary>
    public string Name { get; }

    /// <summary>Broad category, derived from the terms.</summary>
    public AssetClass AssetClass
        => Terms.AssetClass;

    /// <summary>Venue the instrument is listed or traded on; <c>XOFF</c> for over-the-counter products.</summary>
    public Venue Venue { get; }

    /// <summary>Currency prices are quoted in.</summary>
    public Currency Currency { get; }

    /// <summary>What a quoted price means: a price, a percentage of par, a rate, a volatility.</summary>
    public QuoteConvention Quotation { get; }

    /// <summary>Period during which the instrument is listed; open until delisting.</summary>
    public ValidityPeriod Listing { get; }

    /// <summary>
    /// How the instrument trades; null when it cannot be traded in Njord: always for an index, and for an instrument
    /// whose trading rules are not known yet, which can still be researched.
    /// </summary>
    public TradingRules? Trading { get; }

    /// <summary>True when the instrument has trading rules: orders, backtests and live trading require it.</summary>
    public bool IsTradable
        => Trading is not null;

    /// <summary>Asset-class specific terms.</summary>
    public InstrumentTerms Terms { get; }

    /// <summary>True when the instrument is listed at <paramref name="time"/>.</summary>
    public bool IsListedAt(Timestamp time)
        => Listing.Contains(time);

    /// <summary>Identity, name and listing place, e.g. <c>#1842 Apple Inc. common stock (XNAS, USD)</c>.</summary>
    public override string ToString()
        => $"{Id} {Name} ({Venue}, {Currency})";
}
