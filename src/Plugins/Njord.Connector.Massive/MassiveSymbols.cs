using System.Globalization;
using Njord.Domain.Instruments;

namespace Njord.Connector.Massive;

/// <summary>
/// Translates Njord symbols to the tickers of Massive and back: <c>EQ:BRK-B.US</c> ↔ <c>BRK.B</c>, <c>IDX:SPX</c> ↔
/// <c>I:SPX</c>, <c>FX:EURUSD</c> ↔ <c>C:EURUSD</c>, <c>FUT:ES.2026-12</c> ↔ <c>ESZ6</c>,
/// <c>OPT:SPXW.2026-12-18.C.6000</c> ↔ <c>O:SPXW261218C06000000</c>. Massive lists the shares of the United States only.
/// </summary>
internal static class MassiveSymbols
{
    public const string UnitedStates = "US";

    private const string MonthCodes = "FGHJKMNQUVXZ";
    private const int StrikeScale = 1_000;
    private const int OptionSuffixLength = 15;

    #region Shares and funds

    /// <summary>The ticker of a share or a fund, such as <c>BRK.B</c> for <c>EQ:BRK-B.US</c>; null when its market is not in the United States.</summary>
    public static string? ShareTicker(string listing)
    {
        var dot = listing.LastIndexOf('.');
        if (listing[(dot + 1)..] != UnitedStates)
        {
            return null;
        }

        return listing[..dot].Replace('-', '.');
    }

    /// <summary>The Njord symbol of the share or fund listed as <paramref name="ticker"/> in the United States; null if it cannot be written.</summary>
    public static NjordSymbol? ShareSymbol(string ticker, NjordSymbolClass symbolClass)
    {
        var prefix = symbolClass == NjordSymbolClass.Etf ? "ETF" : "EQ";
        if (NjordSymbol.TryParse($"{prefix}:{ticker.Replace('.', '-')}.{UnitedStates}", out var symbol))
        {
            return symbol;
        }

        return null;
    }

    #endregion

    #region Indices and currencies

    public static string IndexTicker(string code)
        => $"I:{code}";

    public static string CurrencyTicker(string pair)
        => $"C:{pair}";

    #endregion

    #region Futures

    /// <summary>The ticker of a future, such as <c>ESZ6</c> for the product <c>ES</c> and December 2026.</summary>
    public static string FutureTicker(string product, int year, int month)
        => $"{product}{MonthCodes[month - 1]}{year % 10}";

    /// <summary>
    /// The Njord symbol of the future <paramref name="ticker"/> of <paramref name="product"/>, such as
    /// <c>FUT:ES.2026-12</c> for <c>ESZ6</c>. The year digits are completed from the last trading day, which falls
    /// in the contract year or the year before it. Null when the ticker does not read so.
    /// </summary>
    public static NjordSymbol? FutureSymbol(string product, string ticker, DateOnly lastTradingDay)
    {
        if (!ticker.StartsWith(product, StringComparison.Ordinal) || ticker.Length < product.Length + 2)
        {
            return null;
        }

        var month = MonthCodes.IndexOf(ticker[product.Length], StringComparison.Ordinal) + 1;
        var digits = ticker[(product.Length + 1)..];
        if (month == 0 || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var yearDigits))
        {
            return null;
        }

        var modulus = (int)Math.Pow(10, digits.Length);
        var year = lastTradingDay.Year - (lastTradingDay.Year % modulus) + yearDigits;
        while (year < lastTradingDay.Year)
        {
            year += modulus;
        }

        if (NjordSymbol.TryParse($"FUT:{product}.{year:0000}-{month:00}", out var symbol))
        {
            return symbol;
        }

        return null;
    }

    #endregion

    #region Options

    /// <summary>
    /// The root of an option at Massive, such as <c>SPXW</c> for the Njord root <c>SPXW</c> or <c>AAPL</c> for
    /// <c>AAPL.US</c>; null when the market of the root is not in the United States.
    /// </summary>
    public static string? OptionRoot(string root)
    {
        if (!root.Contains('.', StringComparison.Ordinal))
        {
            return root;
        }

        return ShareTicker(root);
    }

    /// <summary>The ticker of an option, such as <c>O:SPXW261218C06000000</c>.</summary>
    public static string OptionTicker(string massiveRoot, DateOnly expiry, bool isCall, decimal strike)
    {
        var scaledStrike = (long)(strike * StrikeScale);
        var right = isCall ? 'C' : 'P';
        return $"O:{massiveRoot}{expiry:yyMMdd}{right}{scaledStrike:00000000}";
    }

    /// <summary>The root of the option ticker <paramref name="ticker"/>, such as <c>SPXW</c>; null if it does not read so.</summary>
    public static string? RootOfOptionTicker(string ticker)
    {
        if (!ticker.StartsWith("O:", StringComparison.Ordinal) || ticker.Length <= OptionSuffixLength + 2)
        {
            return null;
        }

        return ticker[2..^OptionSuffixLength];
    }

    /// <summary>
    /// The Njord symbol of an option: <paramref name="massiveRoot"/> as is for an index option, followed by the
    /// country for an equity option; null if it cannot be written.
    /// </summary>
    public static NjordSymbol? OptionSymbol(string massiveRoot, bool isIndexOption, DateOnly expiry, bool isCall, decimal strike)
    {
        var root = isIndexOption ? massiveRoot : $"{massiveRoot.Replace('.', '-')}.{UnitedStates}";
        var right = isCall ? "C" : "P";
        var strikeText = strike.ToString("0.############################", CultureInfo.InvariantCulture);
        if (NjordSymbol.TryParse($"OPT:{root}.{expiry:yyyy-MM-dd}.{right}.{strikeText}", out var symbol))
        {
            return symbol;
        }

        return null;
    }

    #endregion
}
