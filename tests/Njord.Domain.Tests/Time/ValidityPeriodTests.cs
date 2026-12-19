using Njord.Domain.Time;

namespace Njord.Domain.Tests.Time;

public sealed class ValidityPeriodTests
{
    private static readonly Timestamp _start = new(1_000);
    private static readonly Timestamp _end = new(2_000);

    [Fact]
    public void Period_includes_its_start_and_excludes_its_end()
    {
        var period = new ValidityPeriod(_start, _end);

        Assert.False(period.Contains(new Timestamp(999)));
        Assert.True(period.Contains(_start));
        Assert.True(period.Contains(new Timestamp(1_999)));
        Assert.False(period.Contains(_end));
        Assert.False(period.IsOpen);
    }

    [Fact]
    public void Open_period_contains_every_later_instant()
    {
        var period = ValidityPeriod.Since(_start);

        Assert.True(period.IsOpen);
        Assert.True(period.Contains(Timestamp.MaxValue));
        Assert.False(period.Contains(new Timestamp(999)));
    }

    [Fact]
    public void Ending_a_period_keeps_its_start()
    {
        var ended = ValidityPeriod.Since(_start).EndAt(_end);

        Assert.Equal(new ValidityPeriod(_start, _end), ended);
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(500)]
    public void Period_must_end_after_it_starts(long until)
    {
        Assert.Throws<ArgumentException>(() => new ValidityPeriod(_start, new Timestamp(until)));
    }

    [Fact]
    public void Text_shows_both_bounds()
    {
        Assert.Equal("[1970-01-01T00:00:00.000001000Z, open)", ValidityPeriod.Since(_start).ToString());
    }

    [Fact]
    public void Periods_overlap_when_they_share_an_instant()
    {
        var period = new ValidityPeriod(_start, _end);

        Assert.True(period.Overlaps(new ValidityPeriod(new Timestamp(1_999), new Timestamp(3_000))));
        Assert.True(period.Overlaps(ValidityPeriod.Since(new Timestamp(500))));
        Assert.False(period.Overlaps(ValidityPeriod.Since(_end)));
        Assert.False(period.Overlaps(new ValidityPeriod(new Timestamp(500), _start)));
        Assert.True(ValidityPeriod.Since(_end).Overlaps(ValidityPeriod.Since(_start)));
    }
}
