using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.MarketData;

public sealed class DayRangeTests
{
    [Fact]
    public void Range_lists_its_days_in_order()
    {
        var range = new DayRange(new DateOnly(2026, 12, 30), new DateOnly(2027, 1, 2));

        Assert.Equal(4, range.Count);
        Assert.Equal(
            [new DateOnly(2026, 12, 30), new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 2)],
            range.Days);
        Assert.Equal("2026-12-30..2027-01-02", range.ToString());
    }

    [Fact]
    public void Single_day_is_a_range()
    {
        var day = new DateOnly(2026, 12, 21);

        var range = new DayRange(day, day);

        Assert.Equal(1, range.Count);
        Assert.True(range.Contains(day));
        Assert.False(range.Contains(day.AddDays(1)));
    }

    [Fact]
    public void Range_ending_before_it_starts_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new DayRange(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 20)));
    }

    [Fact]
    public void Period_ending_at_midnight_does_not_cover_the_next_day()
    {
        var from = DayRange.StartOf(new DateOnly(2026, 12, 21));
        var until = DayRange.StartOf(new DateOnly(2026, 12, 23));

        var range = DayRange.Covering(from, until);

        Assert.Equal(new DayRange(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 22)), range);
    }

    [Fact]
    public void Period_within_a_day_covers_that_day()
    {
        var from = DayRange.StartOf(new DateOnly(2026, 12, 21)) + TimeSpanNs.FromSeconds(9 * 3_600);

        var range = DayRange.Covering(from, from + new TimeSpanNs(1));

        Assert.Equal(1, range.Count);
        Assert.Equal(new DateOnly(2026, 12, 21), range.First);
    }

    [Fact]
    public void Empty_period_is_rejected()
    {
        var instant = DayRange.StartOf(new DateOnly(2026, 12, 21));

        Assert.Throws<ArgumentException>(() => DayRange.Covering(instant, instant));
    }

    [Fact]
    public void Day_of_an_instant_is_its_utc_day()
    {
        var lastNanosecond = DayRange.StartOf(new DateOnly(2026, 12, 22)) - new TimeSpanNs(1);

        Assert.Equal(new DateOnly(2026, 12, 21), DayRange.DayOf(lastNanosecond));
        Assert.Equal("2026-12-21T00:00:00.000000000Z", DayRange.StartOf(new DateOnly(2026, 12, 21)).ToString());
    }

    [Fact]
    public void Days_are_grouped_into_runs_of_consecutive_days()
    {
        var first = new DateOnly(2026, 12, 1);
        DateOnly[] days = [first.AddDays(4), first, first.AddDays(1), first.AddDays(1), first.AddDays(6), first.AddDays(5)];

        var runs = DayRange.RunsOf(days);

        Assert.Equal([new DayRange(first, first.AddDays(1)), new DayRange(first.AddDays(4), first.AddDays(6))], runs);
    }

    [Fact]
    public void No_day_makes_no_run()
    {
        Assert.Empty(DayRange.RunsOf([]));
    }
}
