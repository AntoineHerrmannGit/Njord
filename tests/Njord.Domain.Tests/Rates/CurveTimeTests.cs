using Njord.Domain.Rates;

namespace Njord.Domain.Tests.Rates;

public sealed class CurveTimeTests
{
    [Theory]
    [InlineData("2026-12-21", "2026-12-21", 0)]
    [InlineData("2026-12-21", "2056-12-21", 30)]
    [InlineData("2026-01-01", "2026-07-02", 182 / 365.0)]
    [InlineData("2027-12-31", "2028-12-30", 365 / 366.0)]
    [InlineData("2024-02-29", "2025-02-28", 1)]
    public void Anniversaries_are_whole_and_days_are_a_share_of_their_year(string start, string end, double years)
        => Assert.Equal(years, CurveTime.YearsBetween(DateOnly.Parse(start, null), DateOnly.Parse(end, null)), 1e-12);

    [Fact]
    public void Maturity_in_the_past_is_refused()
        => Assert.Throws<ArgumentOutOfRangeException>(() => CurveTime.YearsBetween(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 20)));
}
