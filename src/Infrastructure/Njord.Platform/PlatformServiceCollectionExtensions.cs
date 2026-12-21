using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Njord.Domain.Time;
using Njord.Platform.Secrets;
using Njord.Platform.Time;
using Njord.Security.Secrets;

namespace Njord.Platform;

/// <summary>Registers the services of the operating system: time, secrets, network.</summary>
public static class PlatformServiceCollectionExtensions
{
    /// <summary>
    /// Registers the time of the machine: the <see cref="IClock"/> that timestamps, and the <see cref="TimeProvider"/>
    /// that measures timeouts and runs timers.
    /// </summary>
    public static IServiceCollection AddSystemTime(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>Registers the <see cref="ISecretProvider"/> reading the secrets file named in <paramref name="section"/>.</summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddFileSecrets(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        services.Configure<SecretsOptions>(section);
        services.AddSingleton<ISecretProvider>(provider
            => new FileSecretProvider(provider.GetRequiredService<IOptions<SecretsOptions>>().Value.SecretsFileOrDefault()));
        return services;
    }

    /// <summary>
    /// Registers the <see cref="HttpClient"/> the connectors share: one pool of connections for the process, renewed
    /// every 15 minutes so that a change of address of a server is seen.
    /// </summary>
    public static IServiceCollection AddSharedHttpClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(_ => new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) }));
        return services;
    }
}
