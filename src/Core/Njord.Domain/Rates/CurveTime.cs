namespace Njord.Domain.Rates;

/// <summary>Turns dates into the maturities of a <see cref="RateCurve"/>.</summary>
public static class CurveTime
{
    /// <summary>
    /// The years from <paramref name="start"/> to <paramref name="end"/>: the whole years, then the remaining days over
    /// the length of the year they fall in. An anniversary is thus a whole number: thirty years are exactly 30.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="end"/> is before <paramref name="start"/>.</exception>
    public static double YearsBetween(DateOnly start, DateOnly end)
    {
        if (end < start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, $"The maturity is before {start:yyyy-MM-dd}.");
        }

        var wholeYears = end.Year - start.Year;
        if (start.AddYears(wholeYears) > end)
        {
            wholeYears--;
        }

        var lastAnniversary = start.AddYears(wholeYears);
        var nextAnniversary = start.AddYears(wholeYears + 1);
        var remainingDays = end.DayNumber - lastAnniversary.DayNumber;
        var daysInYear = nextAnniversary.DayNumber - lastAnniversary.DayNumber;
        return wholeYears + ((double)remainingDays / daysInYear);
    }
}
