using System.Net;
using Njord.Connector.OfficialRates.Tests.Fakes;
using Njord.Data.Sources;

namespace Njord.Connector.OfficialRates.Tests;

public sealed class CurveDownloadTests
{
    [Theory]
    [InlineData(HttpStatusCode.NotFound, ProviderFailureReason.NotCovered)]
    [InlineData(HttpStatusCode.TooManyRequests, ProviderFailureReason.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ProviderFailureReason.Unavailable)]
    public async Task Refusal_of_the_publisher_is_a_failure_that_names_it(HttpStatusCode status, ProviderFailureReason reason)
    {
        var provider = new FedCurveProvider(new FakePublisher { Outage = status }.CreateDownload());

        var response = await provider.FetchAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(reason, response.Failure?.Reason);
        Assert.Contains("The Federal Reserve", response.Failure!.Message, StringComparison.Ordinal);
        Assert.Empty(response.Curves);
    }

    [Fact]
    public async Task Unreachable_publisher_is_a_failure()
    {
        var provider = new FedCurveProvider(new FakePublisher { IsUnreachable = true }.CreateDownload());

        var response = await provider.FetchAsync(null, TestContext.Current.CancellationToken);

        Assert.Contains("no such host", response.Failure!.Message, StringComparison.Ordinal);
    }
}
