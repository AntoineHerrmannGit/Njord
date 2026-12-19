using Njord.Domain.Time;

namespace Njord.Domain.Tests.Time;

public sealed class TimestampTests
{
    private static readonly Timestamp _marketOpen = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc));

    [Fact]
    public void Unix_epoch_is_zero_nanoseconds()
    {
        Assert.Equal(0, Timestamp.UnixEpoch.Nanoseconds);
        Assert.Equal(DateTime.UnixEpoch, Timestamp.UnixEpoch.ToDateTime());
    }

    [Fact]
    public void Adding_then_subtracting_a_duration_returns_the_same_instant()
    {
        var duration = TimeSpanNs.FromMicroseconds(1_500);

        var later = _marketOpen + duration;

        Assert.Equal(_marketOpen.Nanoseconds + 1_500_000, later.Nanoseconds);
        Assert.Equal(_marketOpen, later - duration);
        Assert.Equal(duration, later - _marketOpen);
    }

    [Fact]
    public void Instants_are_ordered_by_nanoseconds()
    {
        var later = new Timestamp(_marketOpen.Nanoseconds + 1);

        Assert.True(_marketOpen < later);
        Assert.True(later > _marketOpen);
        var same = new Timestamp(_marketOpen.Nanoseconds);
        Assert.True(_marketOpen <= same);
        Assert.True(_marketOpen >= same);
        Assert.True(_marketOpen.CompareTo(later) < 0);
    }

    [Fact]
    public void Arithmetic_overflow_wraps_without_throwing()
    {
        var wrapped = Timestamp.MaxValue + new TimeSpanNs(1);

        Assert.Equal(Timestamp.MinValue, wrapped);
    }

    [Fact]
    public void Date_time_round_trip_keeps_100_nanosecond_resolution()
    {
        var date = new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc).AddTicks(1_234_567);

        var timestamp = Timestamp.FromDateTime(date);

        Assert.Equal(date, timestamp.ToDateTime());
    }

    [Theory]
    [InlineData(199, 1)]
    [InlineData(-1, -1)]
    [InlineData(-100, -1)]
    [InlineData(-101, -2)]
    public void Conversion_to_date_time_rounds_down(long nanoseconds, long expectedTicks)
    {
        var date = new Timestamp(nanoseconds).ToDateTime();

        Assert.Equal(DateTime.UnixEpoch.AddTicks(expectedTicks), date);
    }

    [Fact]
    public void Non_utc_date_is_rejected()
    {
        var local = new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Local);

        Assert.Throws<ArgumentException>(() => Timestamp.FromDateTime(local));
    }

    [Fact]
    public void Date_outside_the_nanosecond_range_is_rejected()
    {
        var tooLate = new DateTime(2263, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var tooEarly = new DateTime(1677, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.Throws<ArgumentOutOfRangeException>(() => Timestamp.FromDateTime(tooLate));
        Assert.Throws<ArgumentOutOfRangeException>(() => Timestamp.FromDateTime(tooEarly));
    }

    [Fact]
    public void Range_limits_convert_to_date_time_and_back()
    {
        var latest = Timestamp.FromDateTime(Timestamp.MaxValue.ToDateTime());
        var earliest = Timestamp.FromDateTime(new DateTime(1677, 9, 22, 0, 0, 0, DateTimeKind.Utc));

        Assert.True(latest <= Timestamp.MaxValue);
        Assert.True(earliest > Timestamp.MinValue);
    }

    [Theory]
    [InlineData(0, "1970-01-01T00:00:00.000000000Z")]
    [InlineData(123, "1970-01-01T00:00:00.000000123Z")]
    [InlineData(-1, "1969-12-31T23:59:59.999999999Z")]
    public void Text_is_iso_8601_with_nanoseconds(long nanoseconds, string expected)
    {
        Assert.Equal(expected, new Timestamp(nanoseconds).ToString());
    }
}
