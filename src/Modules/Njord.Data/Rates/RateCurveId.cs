using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Data.Rates;

/// <summary>
/// Which published curve: its currency, its kind among those of its source, and its source. Written
/// <c>EUR.ALL.ECB</c>: the ECB curve of every government of the euro area; <c>EUR.AAA.ECB</c> is that of the best rated.
/// </summary>
public readonly record struct RateCurveId
{
    private const char Separator = '.';

    /// <summary>Creates an identity.</summary>
    /// <exception cref="ArgumentException">
    /// The currency or the source is not set, or the kind is not 1 to 32 upper-case letters, digits, <c>_</c> or <c>-</c>:
    /// it is used in file names.
    /// </exception>
    public RateCurveId(Currency currency, string kind, DataSource source)
    {
        if (!currency.IsDefined)
        {
            throw new ArgumentException("A curve has a currency.", nameof(currency));
        }

        if (!DataSource.IsValidName(kind))
        {
            throw new ArgumentException($"'{kind}' is not a kind of curve (upper-case letters, digits, '_' or '-').", nameof(kind));
        }

        if (!DataSource.IsValidName(source.Name))
        {
            throw new ArgumentException("A curve has a source.", nameof(source));
        }

        Currency = currency;
        Kind = kind;
        Source = source;
    }

    /// <summary>The currency of the rates.</summary>
    public Currency Currency { get; }

    /// <summary>What the curve is made of, among those of its source, e.g. <c>AAA</c>.</summary>
    public string Kind { get; }

    /// <summary>Who publishes it.</summary>
    public DataSource Source { get; }

    /// <summary>Parses an identity such as <c>EUR.ALL.ECB</c>; false if malformed.</summary>
    public static bool TryParse(string? text, out RateCurveId id)
    {
        id = default;
        var parts = (text ?? string.Empty).Split(Separator);
        if (parts.Length != 3)
        {
            return false;
        }

        if (!Currency.TryParse(parts[0], out var currency) || !DataSource.IsValidName(parts[1]) || !DataSource.IsValidName(parts[2]))
        {
            return false;
        }

        id = new RateCurveId(currency, parts[1], new DataSource(parts[2]));
        return true;
    }

    /// <summary>The identity as written in the configuration, e.g. <c>EUR.ALL.ECB</c>.</summary>
    public override string ToString()
        => $"{Currency}{Separator}{Kind}{Separator}{Source}";
}
