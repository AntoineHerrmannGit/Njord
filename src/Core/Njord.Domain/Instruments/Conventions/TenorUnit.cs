namespace Njord.Domain.Instruments.Conventions;

/// <summary>Unit of a <see cref="Tenor"/>.</summary>
public enum TenorUnit
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Business or calendar days, by convention of the product.</summary>
    Day = 1,

    /// <summary>Weeks.</summary>
    Week = 2,

    /// <summary>Months.</summary>
    Month = 3,

    /// <summary>Years.</summary>
    Year = 4,
}
