using System.Globalization;

namespace Njord.Domain.Instruments;

/// <summary>
/// The grammar of the <see cref="NjordSymbol"/>: upper-case ASCII, the class, a colon, then a code whose form depends on
/// the class. A symbol has a single spelling, so that two spellings never name the same instrument.
/// </summary>
internal static class NjordSymbolGrammar
{
    public const int MaxLength = 64;

    private const int MaxIndexCodeLength = 16;
    private const int MaxTickerLength = 12;
    private const int MaxProductLength = 8;
    private const int CountryLength = 2;
    private const int CurrencyLength = 3;

    /// <summary>The class of <paramref name="prefix"/>, such as <see cref="NjordSymbolClass.Equity"/> for <c>EQ</c>; None if unknown.</summary>
    public static NjordSymbolClass ClassOf(string prefix)
    {
        switch (prefix)
        {
            case "IDX":
                return NjordSymbolClass.Index;
            case "EQ":
                return NjordSymbolClass.Equity;
            case "ETF":
                return NjordSymbolClass.Etf;
            case "FX":
                return NjordSymbolClass.Fx;
            case "FUT":
                return NjordSymbolClass.Future;
            case "OPT":
                return NjordSymbolClass.Option;
            default:
                return NjordSymbolClass.None;
        }
    }

    /// <summary>True when <paramref name="code"/>, the part after the colon, is well formed for <paramref name="symbolClass"/>.</summary>
    public static bool IsValidCode(NjordSymbolClass symbolClass, string code)
    {
        switch (symbolClass)
        {
            case NjordSymbolClass.Index:
                return IsCode(code, MaxIndexCodeLength);
            case NjordSymbolClass.Equity:
            case NjordSymbolClass.Etf:
                return IsListing(code);
            case NjordSymbolClass.Fx:
                return IsCurrencyPair(code);
            case NjordSymbolClass.Future:
                return IsFuture(code);
            case NjordSymbolClass.Option:
                return IsOption(code);
            default:
                return false;
        }
    }

    /// <summary>A ticker and the ISO 3166 country of its market, such as <c>AAPL.US</c>.</summary>
    private static bool IsListing(string code)
    {
        var dot = code.LastIndexOf('.');
        if (dot < 0)
        {
            return false;
        }

        return IsCode(code[..dot], MaxTickerLength) && IsUpperLetters(code[(dot + 1)..], CountryLength);
    }

    /// <summary>Two different ISO 4217 currencies, base then quote, such as <c>EURUSD</c>.</summary>
    private static bool IsCurrencyPair(string code)
    {
        if (code.Length != 2 * CurrencyLength)
        {
            return false;
        }

        var baseCurrency = code[..CurrencyLength];
        var quoteCurrency = code[CurrencyLength..];
        return IsUpperLetters(baseCurrency, CurrencyLength) && IsUpperLetters(quoteCurrency, CurrencyLength) && baseCurrency != quoteCurrency;
    }

    /// <summary>A product code and a contract month, such as <c>ES.2027-03</c>.</summary>
    private static bool IsFuture(string code)
    {
        var dot = code.LastIndexOf('.');
        if (dot < 0)
        {
            return false;
        }

        var product = code[..dot];
        var month = code[(dot + 1)..];
        return IsCode(product, MaxProductLength) && !product.Contains('-', StringComparison.Ordinal) && IsMonth(month);
    }

    /// <summary>An underlying (index code or listing), an expiry date, C or P, and a strike, such as <c>AAPL.US.2026-12-18.P.252.5</c>.</summary>
    private static bool IsOption(string code)
    {
        var segments = code.Split('.');
        var expiry = Array.FindIndex(segments, IsDate);
        if (expiry < 1 || expiry + 2 >= segments.Length)
        {
            return false;
        }

        var underlying = string.Join('.', segments[..expiry]);
        var right = segments[expiry + 1];
        var strike = string.Join('.', segments[(expiry + 2)..]);
        var isUnderlying = IsCode(underlying, MaxIndexCodeLength) || IsListing(underlying);
        return isUnderlying && (right == "C" || right == "P") && IsStrike(strike);
    }

    /// <summary>Upper-case letters, digits and '-', starting with a letter or digit.</summary>
    private static bool IsCode(string code, int maxLength)
    {
        if (code.Length == 0 || code.Length > maxLength || code[0] == '-')
        {
            return false;
        }

        foreach (var character in code)
        {
            if (!char.IsAsciiLetterUpper(character) && !char.IsAsciiDigit(character) && character != '-')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsUpperLetters(string text, int length)
        => text.Length == length && text.All(char.IsAsciiLetterUpper);

    private static bool IsMonth(string text)
        => DateTime.TryParseExact(text, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static bool IsDate(string text)
        => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>A positive decimal in its shortest form: no leading zero, no trailing zero after the point.</summary>
    private static bool IsStrike(string text)
    {
        if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var strike) || strike <= 0)
        {
            return false;
        }

        var shortest = strike.ToString("0.############################", CultureInfo.InvariantCulture);
        return shortest == text;
    }
}
