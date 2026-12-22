using Njord.Connector.OfficialRates.Tests.Fakes;
using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.OfficialRates.Tests;

public sealed class TreasuryCurveProviderTests
{
    private const string File2026 = """
        Date,"1 Mo","1.5 Month","3 Mo","1 Yr","10 Yr","30 Yr"
        12/21/2026,4.31,4.38,4.45,4.76,5.02,5.41
        12/18/2026,4.31,,4.42,4.74,4.98,5.37
        12/17/2026,,,,,,
        """;

    private const string File2025 = """
        Date,"3 Mo","10 Yr"
        12/31/2025,3.60,4.10
        """;

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_year_since_the_day_wanted_is_read_with_the_maturities_it_has()
    {
        var publisher = new FakePublisher().Publish("csv/2025/", File2025).Publish("csv/2026/", File2026);
        var provider = Provider(publisher, new DateOnly(2026, 12, 22));

        var response = await provider.FetchAsync(new DateOnly(2025, 12, 31), Cancellation);

        Assert.Null(response.Failure);
        Assert.Equal(2, publisher.Asked.Count);
        Assert.Equal([new DateOnly(2025, 12, 31), new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 18)], response.Curves.Select(curve => curve.Day));
        var latest = response.Curves[1].Curve;
        Assert.Equal(1 / 12.0, latest.MinimumYears);
        Assert.Equal(30, latest.MaximumYears);
        Assert.Equal(1 / (1 + (0.0438 * 0.125)), latest.DiscountFactorAt(0.125), 1e-12);
        Assert.Equal("USD.PAR.TREASURY", provider.Curve.ToString());
    }

    [Fact]
    public async Task Whole_history_starts_in_1990()
    {
        var publisher = new FakePublisher().Publish("csv/", File2025);

        await Provider(publisher, new DateOnly(1992, 6, 1)).FetchAsync(null, Cancellation);

        Assert.Equal(3, publisher.Asked.Count);
        Assert.Contains("/1990/", publisher.Asked[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task First_days_of_a_year_have_no_file_yet()
    {
        var publisher = new FakePublisher().Publish("csv/2025/", File2025);

        var response = await Provider(publisher, new DateOnly(2026, 1, 1)).FetchAsync(new DateOnly(2025, 12, 31), Cancellation);

        Assert.Null(response.Failure);
        Assert.Single(response.Curves);
    }

    [Theory]
    [InlineData(2025, 6)]
    [InlineData(2026, 3)]
    public async Task Missing_file_of_a_year_already_recorded_is_a_failure(int year, int month)
    {
        var response = await Provider(new FakePublisher(), new DateOnly(2026, 6, 1)).FetchAsync(new DateOnly(year, month, 2), Cancellation);

        Assert.Equal(ProviderFailureReason.NotCovered, response.Failure?.Reason);
    }

    [Theory]
    [InlineData("<!doctype html><html></html>")]
    [InlineData("Date,\"10 Weeks\"\n12/21/2026,4\n")]
    [InlineData("Date,\"1 Yr\"\n2026-12-21,4\n")]
    [InlineData("Date,\"1 Yr\"\n12/21/2026,high\n")]
    public async Task Unexpected_file_is_a_failure_of_the_source(string content)
    {
        var response = await Provider(new FakePublisher().Publish("csv/", content), new DateOnly(2026, 12, 22)).FetchAsync(new DateOnly(2026, 12, 1), Cancellation);

        Assert.Equal(ProviderFailureReason.Unavailable, response.Failure?.Reason);
        Assert.Contains("cannot read", response.Failure!.Message, StringComparison.Ordinal);
    }

    private static TreasuryCurveProvider Provider(FakePublisher publisher, DateOnly today)
        => new(publisher.CreateDownload(), new ReplayClock(DayRange.StartOf(today)));
}
