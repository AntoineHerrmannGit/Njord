using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Sources;
using Njord.Reference;

namespace Njord.Connector.Massive.Tests;

public sealed class MassivePluginRegistrationTests
{
    [Fact]
    public void Registers_its_providers_over_one_connection_with_the_options_read_from_its_settings()
    {
        var services = new ServiceCollection();

        new MassivePluginRegistration().Register(services, Settings(("CallsPerMinute", "unlimited")));

        var provider = Assert.Single(services, service => service.ServiceType == typeof(IHistoricalDataProvider));
        Assert.Equal(typeof(MassiveHistoricalDataProvider), provider.ImplementationType);
        var reference = Assert.Single(services, service => service.ServiceType == typeof(IReferenceDataProvider));
        Assert.Equal(typeof(MassiveReferenceDataProvider), reference.ImplementationType);
        Assert.Single(services, service => service.ServiceType == typeof(MassiveConnection));
        var options = Assert.Single(services, service => service.ServiceType == typeof(MassiveOptions));
        Assert.Equal(MassiveOptions.FreePlan with { CallsPerMinute = null }, options.ImplementationInstance);
    }

    [Fact]
    public void Malformed_setting_is_refused_at_registration()
    {
        Assert.ThrowsAny<ArgumentException>(()
            => new MassivePluginRegistration().Register(new ServiceCollection(), Settings(("CallsPerMinute", "0"))));
    }

    private static IConfiguration Settings(params (string Key, string Value)[] values)
        => new ConfigurationBuilder().AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value))).Build();
}
