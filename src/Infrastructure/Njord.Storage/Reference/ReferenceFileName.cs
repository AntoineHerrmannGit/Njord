using Njord.Domain.Instruments;

namespace Njord.Storage.Reference;

/// <summary>
/// The file of the reference folder each instrument is kept in, after the class of its latest Njord symbol, such as
/// <c>equity.json</c> for <c>EQ:AAPL.US</c>.
/// </summary>
internal static class ReferenceFileName
{
    /// <summary>Every file the store reads and writes, in order.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Of(NjordSymbolClass.Index),
        Of(NjordSymbolClass.Equity),
        Of(NjordSymbolClass.Etf),
        Of(NjordSymbolClass.Fx),
        Of(NjordSymbolClass.Future),
        Of(NjordSymbolClass.Option),
    ];

    /// <summary>The file of <paramref name="symbolClass"/>.</summary>
    public static string Of(NjordSymbolClass symbolClass)
    {
        switch (symbolClass)
        {
            case NjordSymbolClass.Index:
                return "index.json";
            case NjordSymbolClass.Equity:
                return "equity.json";
            case NjordSymbolClass.Etf:
                return "etf.json";
            case NjordSymbolClass.Fx:
                return "fx.json";
            case NjordSymbolClass.Future:
                return "future.json";
            case NjordSymbolClass.Option:
                return "option.json";
            default:
                throw new ArgumentOutOfRangeException(nameof(symbolClass), symbolClass, "A Njord symbol has a class.");
        }
    }
}
