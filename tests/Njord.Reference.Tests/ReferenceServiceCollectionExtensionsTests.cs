using Microsoft.Extensions.DependencyInjection;

namespace Njord.Reference.Tests;

public sealed class ReferenceServiceCollectionExtensionsTests
{
    [Fact]
    public void Resolver_is_the_reference_of_the_process()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IReferenceDataStore>(new InMemoryReferenceDataStore());

        services.AddInstrumentReference();

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        Assert.Same(container.GetRequiredService<InstrumentReference>(), container.GetRequiredService<IInstrumentResolver>());
        Assert.Empty(container.GetRequiredService<InstrumentImport>().Sources);
    }
}
