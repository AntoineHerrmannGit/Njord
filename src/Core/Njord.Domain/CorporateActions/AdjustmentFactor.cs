using System.Globalization;

namespace Njord.Domain.CorporateActions;

/// <summary>The factor a corporate action applies to every price before its ex-date.</summary>
public readonly record struct AdjustmentFactor
{
    /// <summary>Creates a factor.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="factor"/> is not strictly positive.</exception>
    public AdjustmentFactor(DateOnly exDate, decimal factor)
    {
        ExDate = exDate;
        Factor = Guard.Positive(factor);
    }

    /// <summary>Prices before this day are multiplied by the factor.</summary>
    public DateOnly ExDate { get; }

    /// <summary>The factor, e.g. 0.25 for a 4:1 split.</summary>
    public decimal Factor { get; }

    /// <summary>Text such as <c>0.25 before 2026-06-15</c>.</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Factor} before {ExDate:yyyy-MM-dd}");
}
