using System.Runtime.Loader;
using Njord.Plugins.Abstractions;

namespace Njord.Plugins.Tests;

public sealed class PluginLoaderTests : IDisposable
{
    private const string ValidManifest = """
        { "id": "ID", "version": "0.1.0", "assembly": "Njord.Connector.Massive.dll", "processes": ["Host"],
          "registration": "Njord.Connector.Massive.MassivePluginRegistration" }
        """;

    private readonly PluginFolder _plugins = new();

    public void Dispose()
        => _plugins.Dispose();

    [Fact]
    public void Plugin_loads_in_its_own_context_and_registers_through_the_contract_of_the_process()
    {
        _plugins.AddMassive("massive");

        var report = PluginLoader.Load(_plugins.Path, "Host");

        var plugin = Assert.Single(report.Loaded);
        Assert.Empty(report.Failures);
        Assert.Equal("massive", plugin.Manifest.Id);
        Assert.Equal("plugin:massive", AssemblyLoadContext.GetLoadContext(plugin.Registration.Assembly)!.Name);
        Assert.True(typeof(IPluginRegistration).IsAssignableFrom(plugin.Registration));
    }

    [Fact]
    public void Plugin_for_another_process_is_not_loaded()
    {
        _plugins.AddMassive("massive");

        var report = PluginLoader.Load(_plugins.Path, "Ui");

        Assert.Empty(report.Loaded);
        Assert.Empty(report.Failures);
    }

    [Fact]
    public void Missing_plugins_folder_loads_nothing()
    {
        var report = PluginLoader.Load(Path.Combine(_plugins.Path, "none"), "Host");

        Assert.Empty(report.Loaded);
        Assert.Empty(report.Failures);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "id": "broken", "version": "1", "assembly": "Njord.Connector.Massive.dll", "processes": ["Host"] }""")]
    [InlineData("""{ "id": "broken", "version": "1", "assembly": "Missing.dll", "processes": ["Host"], "registration": "X" }""")]
    [InlineData("""{ "id": "broken", "version": "1", "assembly": "../Njord.Connector.Massive.dll", "processes": ["Host"], "registration": "X" }""")]
    [InlineData("""{ "id": "broken", "version": "1", "assembly": "Njord.Connector.Massive.dll", "processes": ["Host"], "registration": "Njord.Connector.Massive.Unknown" }""")]
    [InlineData("""{ "id": "broken", "version": "1", "assembly": "Njord.Connector.Massive.dll", "processes": ["Host"], "registration": "Njord.Connector.Massive.CallPacer" }""")]
    [InlineData("""{ "id": "broken", "version": "1", "assembly": "Njord.Connector.Massive.dll", "processes": ["Host"], "registration": "Njord.Connector.Massive.MassiveHistoricalDataProvider" }""")]
    public void Broken_plugin_is_reported_and_the_others_load(string manifest)
    {
        _plugins.AddMassive("a-massive");
        PluginFolder.WriteManifest(_plugins.AddMassive("b-broken"), manifest);

        var report = PluginLoader.Load(_plugins.Path, "Host");

        Assert.Equal("massive", Assert.Single(report.Loaded).Manifest.Id);
        Assert.EndsWith("b-broken", Assert.Single(report.Failures).Folder, StringComparison.Ordinal);
    }

    [Fact]
    public void Folder_without_a_manifest_is_reported()
    {
        File.Delete(Path.Combine(_plugins.AddMassive("massive"), "plugin.json"));

        var report = PluginLoader.Load(_plugins.Path, "Host");

        Assert.Contains("plugin.json", Assert.Single(report.Failures).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_plugins_with_the_same_id_are_both_left_out()
    {
        PluginFolder.WriteManifest(_plugins.AddMassive("one"), ValidManifest.Replace("ID", "massive", StringComparison.Ordinal));
        PluginFolder.WriteManifest(_plugins.AddMassive("two"), ValidManifest.Replace("ID", "MASSIVE", StringComparison.Ordinal));

        var report = PluginLoader.Load(_plugins.Path, "Host");

        Assert.Empty(report.Loaded);
        Assert.Equal(2, report.Failures.Count);
    }
}
