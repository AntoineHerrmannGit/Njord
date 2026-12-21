using Njord.Data.History;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Storage.MarketData;

namespace Njord.Storage.Tests.MarketData;

public sealed class DayFileNameTests
{
    private static readonly DateOnly _monday = new(2026, 12, 14);

    [Fact]
    public void Name_reads_back_to_the_version_it_describes()
    {
        var knownSince = DayRange.StartOf(_monday) + TimeSpanNs.FromSeconds(23 * 3_600) + new TimeSpanNs(123);
        var name = new DayFileName(_monday, knownSince, true, 1_000_000);

        var text = name.ToString();

        Assert.Equal("2026-12-14.v20261214T230000000000123Z.complete.1000000.parquet", text);
        Assert.True(DayFileName.TryParse(text, out var parsed));
        Assert.Equal(name, parsed);
        Assert.Equal(new StoredDayVersion(_monday, knownSince, true, 1_000_000), parsed!.Describe());
    }

    [Fact]
    public void Incomplete_day_is_named_so()
    {
        var name = new DayFileName(_monday, DayRange.StartOf(_monday), false, 0);

        Assert.Equal("2026-12-14.v20261214T000000000000000Z.incomplete.0.parquet", name.ToString());
    }

    [Theory]
    [InlineData("2026-12-14.parquet")]
    [InlineData("2026-12-14.v20261214T230000000000000Z.complete.3.csv")]
    [InlineData("2026-13-14.v20261214T230000000000000Z.complete.3.parquet")]
    [InlineData("2026-12-14.20261214T230000000000000Z.complete.3.parquet")]
    [InlineData("2026-12-14.v20261214T2300000000000Z.complete.3.parquet")]
    [InlineData("2026-12-14.v20261214T230000000000000Z.done.3.parquet")]
    [InlineData("2026-12-14.v20261214T230000000000000Z.complete.-3.parquet")]
    public void File_that_is_not_a_day_of_history_is_not_read_as_one(string fileName)
    {
        Assert.False(DayFileName.TryParse(fileName, out var name));
        Assert.Null(name);
    }
}
