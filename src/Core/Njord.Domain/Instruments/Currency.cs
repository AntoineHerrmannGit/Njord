namespace Njord.Domain.Instruments;

/// <summary>
/// A currency, identified by its ISO 4217 alphabetic code, e.g. <c>USD</c> or <c>EUR</c>. Stored as a 4-byte integer:
/// comparison is an integer comparison and no string is held, so it is safe on the hot path.
/// </summary>
public readonly record struct Currency
{
    private const int CodeLength = 3;

    private readonly uint _code;

    /// <summary>Creates a currency from its ISO 4217 code.</summary>
    /// <exception cref="ArgumentException"><paramref name="isoCode"/> is not three upper-case letters.</exception>
    public Currency(string isoCode)
        => _code = AsciiCode.TryPack(isoCode, CodeLength, allowDigits: false, out var code)
            ? code
            : throw new ArgumentException($"'{isoCode}' is not an ISO 4217 currency code (three upper-case letters).", nameof(isoCode));

    private Currency(uint code)
        => _code = code;

    /// <summary>No currency: the default value.</summary>
    public static Currency None
        => default;

    /// <summary>False for <see cref="None"/>.</summary>
    public bool IsDefined
        => _code != 0;

    /// <summary>Parses an ISO 4217 code; false if it is not three upper-case letters.</summary>
    public static bool TryParse(ReadOnlySpan<char> isoCode, out Currency currency)
    {
        var parsed = AsciiCode.TryPack(isoCode, CodeLength, allowDigits: false, out var code);
        currency = new Currency(code);
        return parsed;
    }

    /// <summary>The ISO 4217 code, e.g. <c>EUR</c>; <c>None</c> when undefined.</summary>
    public override string ToString()
        => IsDefined ? AsciiCode.Unpack(_code, CodeLength) : nameof(None);
}
