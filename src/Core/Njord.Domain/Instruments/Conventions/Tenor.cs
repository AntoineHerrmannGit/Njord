using System.Globalization;

namespace Njord.Domain.Instruments.Conventions;

/// <summary>
/// A length of time relative to a start date, as markets quote standard products: <c>1D</c>, <c>1W</c>, <c>3M</c>,
/// <c>10Y</c>. Overnight is <c>1D</c>; the start of the period (today, tomorrow, spot) is a convention of the product.
/// </summary>
public readonly record struct Tenor
{
    /// <summary>Creates a tenor.</summary>
    /// <exception cref="ArgumentException"><paramref name="count"/> is not strictly positive, or the unit is not set.</exception>
    public Tenor(int count, TenorUnit unit)
    {
        if (count <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "A tenor must be strictly positive.");
        }

        Count = count;
        Unit = Guard.Defined(unit);
    }

    /// <summary>One day: overnight.</summary>
    public static Tenor Overnight
        => new(1, TenorUnit.Day);

    /// <summary>Number of units.</summary>
    public int Count { get; }

    /// <summary>Unit of time.</summary>
    public TenorUnit Unit { get; }

    /// <summary>False for the default value.</summary>
    public bool IsDefined
        => Count > 0;

    /// <summary>Parses market notation such as <c>3M</c>, <c>10Y</c> or <c>ON</c>; false if malformed.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out Tenor tenor)
    {
        tenor = default;
        if (text.SequenceEqual("ON"))
        {
            tenor = Overnight;
            return true;
        }

        if (text.Length < 2 || !int.TryParse(text[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count <= 0)
        {
            return false;
        }

        var unit = text[^1] switch
        {
            'D' => TenorUnit.Day,
            'W' => TenorUnit.Week,
            'M' => TenorUnit.Month,
            'Y' => TenorUnit.Year,
            _ => TenorUnit.None,
        };
        if (unit == TenorUnit.None)
        {
            return false;
        }

        tenor = new Tenor(count, unit);
        return true;
    }

    /// <summary>Market notation, e.g. <c>10Y</c>.</summary>
    public override string ToString()
        => Unit switch
        {
            TenorUnit.Day => $"{Count}D",
            TenorUnit.Week => $"{Count}W",
            TenorUnit.Month => $"{Count}M",
            TenorUnit.Year => $"{Count}Y",
            _ => "None",
        };
}
