using Microsoft.Extensions.Hosting;

namespace Njord.Host;

/// <summary>Entry point of the Host process.</summary>
internal static class Program
{
    /// <summary>
    /// Runs the Host until it is asked to stop; returns 1 when it cannot start (the reason is logged). With
    /// <c>migrate-history</c> as first argument, copies the history to another folder instead (<see cref="MigrateHistoryCommand"/>);
    /// with <c>import-instruments</c>, imports instruments into the reference (<see cref="ImportInstrumentsCommand"/>);
    /// with <c>update-corporate-actions</c>, updates splits and dividends (<see cref="UpdateCorporateActionsCommand"/>);
    /// with <c>update-rate-curves</c>, downloads the rate curves (<see cref="UpdateRateCurvesCommand"/>);
    /// with <c>run-backtest</c>, runs a backtest (<see cref="RunBacktestCommand"/>);
    /// with <c>check-strategies</c>, compiles the strategies (<see cref="CheckStrategiesCommand"/>).
    /// </summary>
    public static async Task<int> Main(string[] args)
    {
        if (MigrateHistoryCommand.IsAsked(args))
        {
            return await MigrateHistoryCommand.RunAsync(args, Console.Out, CancellationToken.None).ConfigureAwait(false);
        }

        if (ImportInstrumentsCommand.IsAsked(args))
        {
            return await ImportInstrumentsCommand.RunAsync(args, Console.Out, CancellationToken.None).ConfigureAwait(false);
        }

        if (UpdateCorporateActionsCommand.IsAsked(args))
        {
            return await UpdateCorporateActionsCommand.RunAsync(args, Console.Out, CancellationToken.None).ConfigureAwait(false);
        }

        if (UpdateRateCurvesCommand.IsAsked(args))
        {
            return await UpdateRateCurvesCommand.RunAsync(args, Console.Out, CancellationToken.None).ConfigureAwait(false);
        }

        if (RunBacktestCommand.IsAsked(args))
        {
            return await RunBacktestCommand.RunAsync(args, Console.Out, CancellationToken.None).ConfigureAwait(false);
        }

        if (CheckStrategiesCommand.IsAsked(args))
        {
            return await CheckStrategiesCommand.RunAsync(args, Console.Out, CancellationToken.None).ConfigureAwait(false);
        }

        using var host = HostComposition.CreateBuilder(args).Build();
        try
        {
            await host.RunAsync().ConfigureAwait(false);
            return 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException || exception is ArgumentException || exception is IOException)
        {
            // Already logged by the service that failed: another Host is running, or the socket path is unusable.
            return 1;
        }
    }
}
