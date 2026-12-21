using Njord.Data.History;
using Njord.Domain.Time;
using static Njord.Data.Tests.MarketDataSamples;

namespace Njord.Data.Tests.History;

public sealed class SeriesCoverageTests
{
    private static readonly StoredDayVersion _first = new(Monday, RetrievedAt(At(Monday, 23, 0)), true, 10);
    private static readonly StoredDayVersion _corrected = new(Monday, RetrievedAt(At(Monday.AddDays(2), 8, 0)), true, 11);

    [Fact]
    public void Latest_version_is_the_last_known()
    {
        var coverage = new SeriesCoverage(AppleTrades, [_first, _corrected]);

        Assert.Equal(_corrected, coverage.Latest(Monday));
        Assert.Equal([_first, _corrected], coverage.VersionsOf(Monday));
        Assert.Equal([Monday], coverage.Days);
    }

    [Fact]
    public void Version_as_of_an_instant_is_the_latest_known_then()
    {
        var coverage = new SeriesCoverage(AppleTrades, [_first, _corrected]);

        Assert.Null(coverage.AsOf(Monday, _first.KnownSince - new TimeSpanNs(1)));
        Assert.Equal(_first, coverage.AsOf(Monday, _first.KnownSince));
        Assert.Equal(_first, coverage.AsOf(Monday, _corrected.KnownSince - new TimeSpanNs(1)));
        Assert.Equal(_corrected, coverage.AsOf(Monday, Timestamp.MaxValue));
    }

    [Fact]
    public void Day_never_stored_has_no_version()
    {
        var coverage = new SeriesCoverage(AppleTrades, [_first]);

        Assert.Null(coverage.Latest(Monday.AddDays(1)));
        Assert.Empty(coverage.VersionsOf(Monday.AddDays(1)));
    }

    [Fact]
    public void Versions_out_of_order_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new SeriesCoverage(AppleTrades, [_corrected, _first]));
    }
}
