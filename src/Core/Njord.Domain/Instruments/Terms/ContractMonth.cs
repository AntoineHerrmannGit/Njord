namespace Njord.Domain.Instruments.Terms;

/// <summary>Delivery month of a future, e.g. <c>2027-03</c>: a month, not a date.</summary>
public readonly record struct ContractMonth
{
    /// <summary>Creates a contract month.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The year or the month is out of range.</exception>
    public ContractMonth(int year, int month)
    {
        if (year is < 1 or > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), year, "The year must be between 1 and 9999.");
        }

        if (month is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "The month must be between 1 and 12.");
        }

        Year = year;
        Month = month;
    }

    /// <summary>Year.</summary>
    public int Year { get; }

    /// <summary>Month, 1 to 12.</summary>
    public int Month { get; }

    /// <summary>False for the default value.</summary>
    public bool IsDefined
        => Month != 0;

    /// <summary>Year and month, e.g. <c>2027-03</c>.</summary>
    public override string ToString()
        => $"{Year:0000}-{Month:00}";
}
