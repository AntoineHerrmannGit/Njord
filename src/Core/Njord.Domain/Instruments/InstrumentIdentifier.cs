using System.Diagnostics.CodeAnalysis;

namespace Njord.Domain.Instruments;

/// <summary>
/// An external identifier of an instrument: a value in a scheme, qualified by a venue when the scheme is venue-scoped,
/// e.g. <c>ISIN:US0378331005</c> or <c>TICKER:AAPL@XNAS</c>. Standard formats are validated at construction (ISIN and
/// FIGI check digits), so malformed vendor data is rejected at the boundary. Never used on the hot path.
/// </summary>
public sealed record InstrumentIdentifier
{
    private const int MaxValueLength = 64;

    /// <summary>Creates an identifier.</summary>
    /// <exception cref="ArgumentException">The value is not valid for the scheme, or the venue is missing or undefined.</exception>
    public InstrumentIdentifier(IdentifierScheme scheme, string value, Venue? venue = null)
    {
        var error = FindError(scheme, value, venue);
        if (error is not null)
        {
            throw new ArgumentException(error, nameof(value));
        }

        Scheme = scheme;
        Value = value;
        Venue = venue;
    }

    /// <summary>The naming system.</summary>
    public IdentifierScheme Scheme { get; }

    /// <summary>The identifier within the scheme, e.g. <c>US0378331005</c>.</summary>
    public string Value { get; }

    /// <summary>The venue the value is unique on; required for venue-scoped schemes such as tickers.</summary>
    public Venue? Venue { get; }

    /// <summary>Creates an identifier from external data; false, without throwing, if it is not valid.</summary>
    public static bool TryCreate(
        IdentifierScheme scheme, string value, Venue? venue, [NotNullWhen(true)] out InstrumentIdentifier? identifier)
    {
        identifier = FindError(scheme, value, venue) is null ? new InstrumentIdentifier(scheme, value, venue) : null;
        return identifier is not null;
    }

    /// <summary>Scheme, value and venue, e.g. <c>TICKER:AAPL@XNAS</c>.</summary>
    public override string ToString()
        => Venue is { } venue ? $"{Scheme}:{Value}@{venue}" : $"{Scheme}:{Value}";

    private static string? FindError(IdentifierScheme scheme, string value, Venue? venue)
    {
        if (scheme.Name is null)
        {
            return "The identifier scheme is undefined.";
        }

        if (string.IsNullOrEmpty(value) || value.Length > MaxValueLength || value.Any(char.IsWhiteSpace))
        {
            return $"'{value}' is not a {scheme} value (1 to {MaxValueLength} characters, no white space).";
        }

        if (venue is { IsDefined: false })
        {
            return "The venue is undefined.";
        }

        if (scheme.IsVenueScoped && venue is null)
        {
            return $"A {scheme} identifier needs a venue.";
        }

        if ((scheme == IdentifierScheme.Isin && !IsinCode.IsValid(value)) || (scheme == IdentifierScheme.Figi && !FigiCode.IsValid(value)))
        {
            return $"'{value}' is not a valid {scheme} (format or check digit).";
        }

        return null;
    }
}
