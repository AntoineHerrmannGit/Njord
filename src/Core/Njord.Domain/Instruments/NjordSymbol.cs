using System.Diagnostics.CodeAnalysis;

namespace Njord.Domain.Instruments;

/// <summary>
/// The name of an instrument in Njord, readable by its users and independent of any data provider: its class, a colon,
/// then its code in that class, e.g. <c>IDX:SPX</c> for the S&amp;P 500 index, <c>ETF:SPY.US</c> for the fund that
/// tracks it, <c>EQ:AAPL.US</c>, <c>FX:EURUSD</c>, <c>FUT:ES.2027-03</c> or <c>OPT:SPX.2026-12-18.C.6000</c>. Each
/// instrument has one symbol at a date; a symbol may change over time (a new ticker), while the
/// <see cref="InstrumentId"/> behind it never does. The codes of the providers, such as <c>I:SPX</c> or <c>^GSPC</c>,
/// are identifiers of their own.
/// </summary>
public sealed record NjordSymbol
{
    private NjordSymbol(NjordSymbolClass symbolClass, string text)
    {
        Class = symbolClass;
        Text = text;
    }

    /// <summary>The class, before the colon.</summary>
    public NjordSymbolClass Class { get; }

    /// <summary>The whole symbol, such as <c>EQ:AAPL.US</c>.</summary>
    public string Text { get; }

    /// <summary>The country of the listing of a share or a fund, such as <c>US</c>; null for the other classes.</summary>
    public string? Country
    {
        get
        {
            if (Class != NjordSymbolClass.Equity && Class != NjordSymbolClass.Etf)
            {
                return null;
            }

            return Text[(Text.LastIndexOf('.') + 1)..];
        }
    }

    /// <summary>Reads a symbol written in its single spelling.</summary>
    /// <exception cref="ArgumentException"><paramref name="text"/> is not a Njord symbol.</exception>
    public static NjordSymbol Parse(string text)
    {
        if (!TryParse(text, out var symbol))
        {
            throw new ArgumentException(
                $"'{text}' is not a Njord symbol, such as IDX:SPX, EQ:AAPL.US, ETF:SPY.US, FX:EURUSD, FUT:ES.2027-03 or OPT:SPX.2026-12-18.C.6000.",
                nameof(text));
        }

        return symbol;
    }

    /// <summary>Reads a symbol written in its single spelling; false, without throwing, if it is not one.</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out NjordSymbol? symbol)
    {
        symbol = null;
        if (string.IsNullOrEmpty(text) || text.Length > NjordSymbolGrammar.MaxLength)
        {
            return false;
        }

        var colon = text.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return false;
        }

        var symbolClass = NjordSymbolGrammar.ClassOf(text[..colon]);
        if (!NjordSymbolGrammar.IsValidCode(symbolClass, text[(colon + 1)..]))
        {
            return false;
        }

        symbol = new NjordSymbol(symbolClass, text);
        return true;
    }

    /// <summary>The symbol as a dated identifier of the instrument, in the scheme <see cref="IdentifierScheme.Njord"/>.</summary>
    public InstrumentIdentifier ToIdentifier()
        => new(IdentifierScheme.Njord, Text);

    /// <summary>The whole symbol.</summary>
    public override string ToString()
        => Text;
}
