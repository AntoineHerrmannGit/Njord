using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;
using Njord.Domain.Time;

namespace Njord.Data.Tests.Rates;

public sealed class RateCurveHistoryTests
{
    private static readonly RateCurveId _id = new(new Currency("USD"), "GOV", new DataSource("FED"));
    private static readonly DateOnly _friday = new(2026, 12, 11);
    private static readonly Timestamp _first = DayRange.StartOf(new DateOnly(2026, 12, 15));
    private static readonly Timestamp _second = DayRange.StartOf(new DateOnly(2026, 12, 22));

    [Fact]
    public void Nothing_recorded_finds_nothing()
    {
        var history = RateCurveHistory.Empty(_id);

        Assert.Null(history.FindOn(_friday));
        Assert.Null(history.FindOn(DateOnly.MinValue));
        Assert.Null(history.LastDay);
        Assert.Null(history.LastCheck);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(14, true)]
    [InlineData(15, false)]
    [InlineData(-1, false)]
    public void Day_without_curve_takes_the_last_one_but_not_a_stale_nor_a_later_one(int daysAfter, bool found)
    {
        var history = RateCurveHistory.Empty(_id).With([Published(_friday, 4)], _first);

        Assert.Equal(found, history.FindOn(_friday.AddDays(daysAfter))?.Day == _friday);
    }

    [Fact]
    public void Same_figures_again_add_no_version()
    {
        var history = RateCurveHistory.Empty(_id).With([Published(_friday, 4)], _first).With([Published(_friday, 4)], _second);

        Assert.Equal(_first, Assert.Single(history.Versions).KnownSince);
        Assert.Equal(_second, history.LastCheck);
    }

    [Fact]
    public void Revision_is_another_version_and_the_earlier_one_stays_readable()
    {
        var history = RateCurveHistory.Empty(_id).With([Published(_friday, 4)], _first).With([Published(_friday, 4.1)], _second);

        Assert.Equal(2, history.Versions.Count);
        Assert.Equal(_second, history.FindOn(_friday)?.KnownSince);
        Assert.Equal(_first, history.FindOn(_friday, _first)?.KnownSince);
        Assert.Null(history.FindOn(_friday, Timestamp.UnixEpoch));
    }

    [Fact]
    public void Return_to_earlier_figures_is_a_version_too()
    {
        var history = RateCurveHistory.Empty(_id)
            .With([Published(_friday, 4)], _first)
            .With([Published(_friday, 4.1)], _second)
            .With([Published(_friday, 4)], _second + new TimeSpanNs(1));

        Assert.Equal(3, history.Versions.Count);
    }

    [Fact]
    public void Day_no_longer_published_is_kept_and_days_are_in_order()
    {
        var history = RateCurveHistory.Empty(_id).With([Published(_friday, 4)], _first).With([Published(_friday.AddDays(-1), 3)], _second);

        Assert.Equal([_friday.AddDays(-1), _friday], history.Versions.Select(version => version.Day));
        Assert.Equal(_friday, history.LastDay);
    }

    [Fact]
    public void Two_curves_on_one_day_are_refused()
        => Assert.Throws<ArgumentException>(() => RateCurveHistory.Empty(_id).With([Published(_friday, 4), Published(_friday, 5)], _first));

    private static PublishedRateCurve Published(DateOnly day, double percent)
        => new(day, new ParYieldCurve([new ParYield(10, percent)]));
}
