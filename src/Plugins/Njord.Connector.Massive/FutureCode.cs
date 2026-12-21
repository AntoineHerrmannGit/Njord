using System.Globalization;
using Njord.Domain.Instruments;

namespace Njord.Connector.Massive;

/// <summary>The parts of the Njord symbol of a future, such as <c>ES</c>, 2026 and 12 for <c>FUT:ES.2026-12</c>.</summary>
/// <param name="Product">The product code.</param>
/// <param name="Year">The year of the contract month.</param>
/// <param name="Month">The contract month, 1 to 12.</param>
internal sealed record FutureCode(string Product, int Year, int Month)
{
    /// <summary>The parts of <paramref name="symbol"/>, a valid symbol of the class <see cref="NjordSymbolClass.Future"/>.</summary>
    public static FutureCode Of(NjordSymbol symbol)
    {
        var code = symbol.Text[(symbol.Text.IndexOf(':', StringComparison.Ordinal) + 1)..];
        var dot = code.LastIndexOf('.');
        var month = DateOnly.ParseExact($"{code[(dot + 1)..]}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new FutureCode(code[..dot], month.Year, month.Month);
    }
}
