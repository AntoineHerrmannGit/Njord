using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Rates;
using Njord.Plugins.Abstractions;

namespace Njord.Connector.OfficialRates;

/// <summary>
/// The entry point of the plugin: registers one <see cref="IRateCurveProvider"/> per curve. It has no setting. The
/// process provides the shared <see cref="HttpClient"/> and the clock.
/// </summary>
public sealed class OfficialRatesPluginRegistration : IPluginRegistration
{
    /// <summary>The identifier of the plugin, in its manifest.</summary>
    public const string PluginId = "official-rates";

    /// <inheritdoc />
    public void Register(IServiceCollection services, IConfiguration settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<CurveDownload>();
        services.AddSingleton<IRateCurveProvider, FedCurveProvider>();
        services.AddSingleton<IRateCurveProvider, TreasuryCurveProvider>();
        services.AddSingleton<IRateCurveProvider, EcbAllGovernmentsCurveProvider>();
        services.AddSingleton<IRateCurveProvider, EcbBestRatedCurveProvider>();
    }
}
