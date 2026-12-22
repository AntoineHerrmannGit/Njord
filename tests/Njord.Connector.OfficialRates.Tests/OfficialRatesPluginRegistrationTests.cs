using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Connector.OfficialRates.Tests.Fakes;
using Njord.Data.Rates;
using Njord.Domain.Time;

namespace Njord.Connector.OfficialRates.Tests;

public sealed class OfficialRatesPluginRegistrationTests
{
    [Fact]
    public void Each_curve_has_its_provider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new HttpClient(new FakePublisher()));
        services.AddSingleton<IClock>(new ReplayClock(Timestamp.UnixEpoch));

        new OfficialRatesPluginRegistration().Register(services, new ConfigurationBuilder().Build());

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.Equal(
            ["EUR.AAA.ECB", "EUR.ALL.ECB", "USD.GOV.FED", "USD.PAR.TREASURY"],
            container.GetServices<IRateCurveProvider>().Select(provider => provider.Curve.ToString()).Order(StringComparer.Ordinal));
    }
}
