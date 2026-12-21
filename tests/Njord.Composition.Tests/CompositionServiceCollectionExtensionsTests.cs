using Microsoft.Extensions.DependencyInjection;

namespace Njord.Composition.Tests;

public sealed class CompositionServiceCollectionExtensionsTests
{
    [Fact]
    public void Factory_holds_every_service_registered_for_the_port()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IGreeter>(new Greeter("en"));
        services.AddSingleton<IGreeter>(new Greeter("fr"));

        services.AddKeyedServiceFactory<string, IGreeter>();
        services.AddKeyedServiceFactory<string, IGreeter>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        var factory = provider.GetRequiredService<IServiceFactory<string, IGreeter>>();
        Assert.Equal(["en", "fr"], factory.Keys);
        Assert.Single(services, service => service.ServiceType == typeof(IServiceFactory<string, IGreeter>));
    }
}
