using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Domain.Time;
using Njord.Platform.Secrets;
using Njord.Platform.Time;
using Njord.Security.Secrets;

namespace Njord.Platform.Tests;

public sealed class PlatformServiceCollectionExtensionsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-platform-").FullName;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Time_is_the_time_of_the_machine()
    {
        var services = new ServiceCollection();

        services.AddSystemTime();

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.IsType<SystemClock>(container.GetRequiredService<IClock>());
        Assert.Same(TimeProvider.System, container.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public async Task Secrets_are_read_from_the_file_of_its_section()
    {
        var file = Path.Combine(_folder, "secrets.json");
        await File.WriteAllTextAsync(file, """{ "vendor.api_key": "key" }""", TestContext.Current.CancellationToken);
        var services = new ServiceCollection();

        services.AddFileSecrets(new ConfigurationBuilder().AddInMemoryCollection([new KeyValuePair<string, string?>("SecretsFile", file)]).Build());

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        var secret = await container.GetRequiredService<ISecretProvider>().FindSecretAsync("vendor.api_key", TestContext.Current.CancellationToken);
        Assert.Equal("key", secret);
    }

    [Fact]
    public void Secrets_file_left_out_is_in_the_roaming_folder_of_the_user()
    {
        var file = new SecretsOptions().SecretsFileOrDefault();

        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Njord", "secrets.json"), file);
    }

    [Fact]
    public void Connectors_share_one_http_client()
    {
        var services = new ServiceCollection();

        services.AddSharedHttpClient();
        services.AddSharedHttpClient();

        using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.Same(container.GetRequiredService<HttpClient>(), container.GetRequiredService<HttpClient>());
        Assert.Single(services, service => service.ServiceType == typeof(HttpClient));
    }
}
