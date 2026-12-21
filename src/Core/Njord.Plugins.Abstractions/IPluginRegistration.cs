using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Njord.Plugins.Abstractions;

/// <summary>
/// The entry point of a plugin, named by its manifest: registers the services of the plugin, such as the providers it
/// implements a port of the process with, before the process builds its container. Created by its public constructor
/// without parameter.
/// </summary>
public interface IPluginRegistration
{
    /// <summary>
    /// Registers the services of the plugin in <paramref name="services"/>. Reads <paramref name="settings"/> at once,
    /// and throws <see cref="ArgumentException"/> when one is malformed: the plugin is then left out, and the others work.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="settings">The section <c>Njord:Plugins:&lt;id&gt;</c> of the configuration of the process.</param>
    void Register(IServiceCollection services, IConfiguration settings);
}
