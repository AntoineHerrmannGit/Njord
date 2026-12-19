using Njord.Domain.Time;

namespace Njord.Domain.Instruments;

/// <summary>
/// A tradable instrument as the business sees it: one security, on one venue, in one currency, with its internal
/// identity. External identifiers are not held here but in <see cref="IdentifierMapping"/>. Used outside the hot path
/// (reference data, user interface, research); the hot path only sees <see cref="InstrumentId"/>.
/// </summary>
public sealed record Instrument
{
    /// <summary>Creates an instrument.</summary>
    /// <exception cref="ArgumentException">A field is unassigned, undefined or blank.</exception>
    public Instrument(InstrumentId id, string name, AssetClass assetClass, Venue venue, Currency currency, ValidityPeriod listing)
    {
        if (!id.IsAssigned)
        {
            throw new ArgumentException("An instrument needs an assigned identifier.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("An instrument needs a name.", nameof(name));
        }

        if (assetClass == AssetClass.None || !Enum.IsDefined(assetClass))
        {
            throw new ArgumentException($"'{assetClass}' is not an asset class.", nameof(assetClass));
        }

        if (!venue.IsDefined)
        {
            throw new ArgumentException("An instrument needs a venue.", nameof(venue));
        }

        if (!currency.IsDefined)
        {
            throw new ArgumentException("An instrument needs a currency.", nameof(currency));
        }

        Id = id;
        Name = name;
        AssetClass = assetClass;
        Venue = venue;
        Currency = currency;
        Listing = listing;
    }

    /// <summary>Internal identity, which never changes.</summary>
    public InstrumentId Id { get; }

    /// <summary>Descriptive name, e.g. <c>Apple Inc. common stock</c>.</summary>
    public string Name { get; }

    /// <summary>Broad category.</summary>
    public AssetClass AssetClass { get; }

    /// <summary>Venue the instrument is listed on.</summary>
    public Venue Venue { get; }

    /// <summary>Currency prices are quoted in.</summary>
    public Currency Currency { get; }

    /// <summary>Period during which the instrument is listed; open until delisting.</summary>
    public ValidityPeriod Listing { get; }

    /// <summary>True when the instrument is listed at <paramref name="time"/>.</summary>
    public bool IsListedAt(Timestamp time)
        => Listing.Contains(time);

    /// <summary>Identity, name and listing place, e.g. <c>#1842 Apple Inc. common stock (XNAS, USD)</c>.</summary>
    public override string ToString()
        => $"{Id} {Name} ({Venue}, {Currency})";
}
