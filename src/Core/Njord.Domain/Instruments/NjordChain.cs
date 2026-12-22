using System.Diagnostics.CodeAnalysis;

namespace Njord.Domain.Instruments;

/// <summary>
/// A family of contracts written in the Njord language, to name them all at once: every future of a product, such as
/// <c>FUT:ES</c>, or every option of a root, such as <c>OPT:SPXW</c> or <c>OPT:AAPL.US</c>. A family is not an
/// instrument: its members are the <see cref="NjordSymbol"/> that start with it, such as <c>FUT:ES.2027-03</c>.
/// </summary>
public sealed record NjordChain
{
    private NjordChain(NjordSymbolClass symbolClass, string root, string text)
    {
        Class = symbolClass;
        Root = root;
        Text = text;
    }

    /// <summary><see cref="NjordSymbolClass.Future"/> or <see cref="NjordSymbolClass.Option"/>.</summary>
    public NjordSymbolClass Class { get; }

    /// <summary>The product of the futures, such as <c>ES</c>, or the root of the options, such as <c>SPXW</c> or <c>AAPL.US</c>.</summary>
    public string Root { get; }

    /// <summary>The whole family, such as <c>FUT:ES</c>.</summary>
    public string Text { get; }

    /// <summary>Reads a family written in its single spelling.</summary>
    /// <exception cref="ArgumentException"><paramref name="text"/> is not a family of contracts.</exception>
    public static NjordChain Parse(string text)
    {
        if (!TryParse(text, out var chain))
        {
            throw new ArgumentException($"'{text}' is not a family of contracts, such as FUT:ES, OPT:SPXW or OPT:AAPL.US.", nameof(text));
        }

        return chain;
    }

    /// <summary>Reads a family written in its single spelling; false, without throwing, if it is not one.</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out NjordChain? chain)
    {
        chain = null;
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
        var root = text[(colon + 1)..];
        if (!NjordSymbolGrammar.IsValidChainRoot(symbolClass, root))
        {
            return false;
        }

        chain = new NjordChain(symbolClass, root, text);
        return true;
    }

    /// <summary>True when <paramref name="symbol"/> is a contract of this family.</summary>
    public bool Contains(NjordSymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Class == Class && symbol.Text.StartsWith($"{Text}.", StringComparison.Ordinal);
    }

    /// <summary>The whole family.</summary>
    public override string ToString()
        => Text;
}
