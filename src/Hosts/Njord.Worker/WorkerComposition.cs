using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Backtest;
using Njord.Backtest.Requests;
using Njord.Data;
using Njord.Engine;
using Njord.Platform;
using Njord.Reference;
using Njord.Storage;

namespace Njord.Worker;

/// <summary>
/// Composes the Worker: the local files, the reference and the backtest, with the configuration given by the Host. It has
/// neither plugin nor network, and logs nothing: its output is read by the Host.
/// </summary>
internal static class WorkerComposition
{
    /// <summary>Builds the services from <paramref name="configuration"/>; the container is checked.</summary>
    public static IHost Build(IReadOnlyDictionary<string, string?> configuration)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(configuration);
        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
        var data = builder.Configuration.GetSection("Njord:Data");
        builder.Services
            .AddSystemTime()
            .AddParquetMarketDataStore(data)
            .AddJsonReferenceDataStore(data)
            .AddBacktestRunStore(data)
            .AddInstrumentReference()
            .AddMarketRules(builder.Configuration.GetSection("Njord:Reference"))
            .AddMarketDataHistory(data)
            .AddTradingAgents()
            .AddBacktest();
        return builder.Build();
    }

    /// <summary>The service that runs the backtest.</summary>
    public static BacktestRunner RunnerOf(IHost worker)
        => worker.Services.GetRequiredService<BacktestRunner>();
}
