using System.Globalization;

namespace Njord.Domain.Instruments;

/// <summary>The parts of the Njord symbol of an option, such as <c>SPXW</c>, 2026-12-18, a call and 6000 for <c>OPT:SPXW.2026-12-18.C.6000</c>.</summary>
/// <param name="Root">The Njord root, such as <c>SPXW</c> or <c>AAPL.US</c>.</param>
/// <param name="Expiry">The expiry date.</param>
/// <param name="IsCall">True for a call, false for a put.</param>
/// <param name="Strike">The strike.</param>
public sealed record OptionCode(string Root, DateOnly Expiry, bool IsCall, decimal Strike)
{
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>The parts of <paramref name="symbol"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="symbol"/> is not of the class <see cref="NjordSymbolClass.Option"/>.</exception>
    public static OptionCode Of(NjordSymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        if (symbol.Class != NjordSymbolClass.Option)
        {
            throw new ArgumentException($"{symbol} is not an option.", nameof(symbol));
        }

        var code = symbol.Text[(symbol.Text.IndexOf(':', StringComparison.Ordinal) + 1)..];
        var segments = code.Split('.');
        var expiry = Array.FindIndex(segments, segment => DateOnly.TryParseExact(segment, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
        return new OptionCode(
            string.Join('.', segments[..expiry]),
            DateOnly.ParseExact(segments[expiry], DayFormat, CultureInfo.InvariantCulture),
            segments[expiry + 1] == "C",
            decimal.Parse(string.Join('.', segments[(expiry + 2)..]), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
    }
}
