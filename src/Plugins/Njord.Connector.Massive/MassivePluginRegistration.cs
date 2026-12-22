using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Sources;
using Njord.Plugins.Abstractions;
using Njord.Reference;

namespace Njord.Connector.Massive;

/// <summary>
/// The entry point of the Massive plugin: registers its <see cref="IHistoricalDataProvider"/> and its
/// <see cref="IReferenceDataProvider"/> over one <see cref="MassiveConnection"/>, with the options read from its settings.
/// The process provides the shared <see cref="HttpClient"/>, the secrets, the codes of the providers and the clock.
/// </summary>
public sealed class MassivePluginRegistration : IPluginRegistration
{
    /// <summary>The identifier of the plugin, in its manifest and as the name of its configuration section.</summary>
    public const string PluginId = "massive";

    /// <inheritdoc />
    /// <exception cref="ArgumentException">A setting is malformed.</exception>
    public void Register(IServiceCollection services, IConfiguration settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(MassiveSettings.Read(settings));
        services.AddSingleton<MassiveConnection>();
        services.AddSingleton<IHistoricalDataProvider, MassiveHistoricalDataProvider>();
        services.AddSingleton<IReferenceDataProvider, MassiveReferenceDataProvider>();
    }
}
