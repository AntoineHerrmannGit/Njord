using Njord.Domain.MarketData;

namespace Njord.Domain.Instruments;

/// <summary>
/// The naming system an external identifier belongs to: a standard (ISIN, FIGI), a venue ticker, or a vendor or broker
/// code brought by a connector. Open-ended, so a new connector needs no change to the core.
/// </summary>
public readonly record struct IdentifierScheme
{
    private const int MaxNameLength = 32;

    /// <summary>Creates a scheme.</summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> is empty, longer than 32 characters, or not made of upper-case letters, digits, '_' or '-'.
    /// </exception>
    public IdentifierScheme(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || !name.All(IsAllowed))
        {
            throw new ArgumentException(
                $"'{name}' is not a scheme name (1 to {MaxNameLength} upper-case letters, digits, '_' or '-').", nameof(name));
        }

        Name = name;
    }

    /// <summary>ISO 6166 International Securities Identification Number.</summary>
    public static IdentifierScheme Isin
        => new("ISIN");

    /// <summary>Financial Instrument Global Identifier.</summary>
    public static IdentifierScheme Figi
        => new("FIGI");

    /// <summary>Ticker symbol, only meaningful on a given venue.</summary>
    public static IdentifierScheme Ticker
        => new("TICKER");

    /// <summary>The <see cref="NjordSymbol"/>, the name of an instrument in Njord.</summary>
    public static IdentifierScheme Njord
        => new("NJORD");

    /// <summary>
    /// The codes of a data provider, such as <c>I:SPX</c> at <c>MASSIVE</c>: the scheme is named after its source.
    /// </summary>
    /// <exception cref="ArgumentException">The source has the name of a standard scheme.</exception>
    public static IdentifierScheme ForSource(DataSource source)
    {
        var scheme = new IdentifierScheme(source.Name);
        if (scheme == Njord || scheme == Isin || scheme == Figi || scheme == Ticker)
        {
            throw new ArgumentException($"A source cannot be named {source}: it is the name of a standard scheme.", nameof(source));
        }

        return scheme;
    }

    /// <summary>Name of the scheme, e.g. <c>ISIN</c>.</summary>
    public string Name { get; }

    /// <summary>True for schemes whose values are only unique on a venue, such as tickers.</summary>
    public bool IsVenueScoped
        => this == Ticker;

    /// <summary>The scheme name.</summary>
    public override string ToString()
        => Name ?? string.Empty;

    private static bool IsAllowed(char character)
        => char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character is '_' or '-';
}
