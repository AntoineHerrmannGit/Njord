using System.Runtime.Loader;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Sources;

namespace Njord.Plugins.Tests;

public sealed class PluginServiceCollectionExtensionsTests : IDisposable
{
    private readonly PluginFolder _plugins = new();

    public void Dispose()
        => _plugins.Dispose();

    [Fact]
    public void Plugin_registers_its_provider_against_the_port_of_the_process()
    {
        _plugins.AddMassive("massive");

        var services = AddPlugins();

        var provider = Assert.Single(services, service => service.ServiceType == typeof(IHistoricalDataProvider));
        Assert.Equal("plugin:massive", AssemblyLoadContext.GetLoadContext(provider.ImplementationType!.Assembly)!.Name);
        var report = ReportOf(services);
        Assert.Equal("massive", Assert.Single(report.Loaded).Manifest.Id);
        Assert.Empty(report.Failures);
    }

    [Fact]
    public void Plugin_with_a_malformed_setting_registers_nothing_and_says_why()
    {
        _plugins.AddMassive("massive");

        var services = AddPlugins(("Njord:Plugins:massive:BaseAddress", "http://api.massive.com"));

        Assert.Equal([typeof(PluginLoadReport)], services.Select(service => service.ServiceType));
        var report = ReportOf(services);
        Assert.Empty(report.Loaded);
        Assert.Contains("https", Assert.Single(report.Failures).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_plugins_folder_registers_only_the_report()
    {
        var services = AddPlugins(("Njord:PluginsFolder", Path.Combine(_plugins.Path, "missing")));

        Assert.Equal([typeof(PluginLoadReport)], services.Select(service => service.ServiceType));
        Assert.Empty(ReportOf(services).Loaded);
    }

    private ServiceCollection AddPlugins(params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?> { ["Njord:PluginsFolder"] = _plugins.Path };
        foreach (var setting in settings)
        {
            values[setting.Key] = setting.Value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddPlugins(configuration, "Host");
        return services;
    }

    private static PluginLoadReport ReportOf(ServiceCollection services)
        => (PluginLoadReport)Assert.Single(services, service => service.ServiceType == typeof(PluginLoadReport)).ImplementationInstance!;
}
