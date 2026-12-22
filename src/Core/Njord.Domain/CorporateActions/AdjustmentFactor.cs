using System.Globalization;

namespace Njord.Domain.CorporateActions;

/// <summary>The factors a corporate action applies to every price and volume before its ex-date.</summary>
public readonly record struct AdjustmentFactor
{
    /// <summary>Creates a factor.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A factor is not strictly positive.</exception>
    public AdjustmentFactor(DateOnly exDate, decimal factor, decimal volumeFactor = 1m)
    {
        ExDate = exDate;
        Factor = Guard.Positive(factor);
        VolumeFactor = Guard.Positive(volumeFactor);
    }

    /// <summary>Prices before this day are multiplied by the factor.</summary>
    public DateOnly ExDate { get; }

    /// <summary>The factor, e.g. 0.25 for a 4:1 split.</summary>
    public decimal Factor { get; }

    /// <summary>Volumes before this day are multiplied by this factor, e.g. 4 for a 4:1 split; 1 for a cash dividend.</summary>
    public decimal VolumeFactor { get; }

    /// <summary>Text such as <c>0.25 before 2026-06-15</c>.</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Factor} before {ExDate:yyyy-MM-dd}");
}
