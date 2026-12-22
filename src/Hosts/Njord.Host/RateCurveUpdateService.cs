using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Njord.Data.Rates;

namespace Njord.Host;

/// <summary>
/// Keeps the rate curves the user loaded up to date while the Host runs: when it starts, then every hour, those whose
/// source last answered over a day ago are updated. A source out of order is thus asked again an hour later.
/// </summary>
internal sealed class RateCurveUpdateService : BackgroundService
{
    private static readonly TimeSpan _period = TimeSpan.FromHours(1);

    private readonly RateCurveUpdate _update;
    private readonly TimeProvider _time;
    private readonly ILogger<RateCurveUpdateService> _logger;

    public RateCurveUpdateService(RateCurveUpdate update, TimeProvider time, ILogger<RateCurveUpdateService> logger)
    {
        _update = update;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_period, _time);
        do
        {
            foreach (var curve in _update.Curves)
            {
                await UpdateIfOutdatedAsync(curve, stoppingToken).ConfigureAwait(false);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task UpdateIfOutdatedAsync(RateCurveId curve, CancellationToken stopping)
    {
        try
        {
            if (!await _update.IsLoadedAndOutdatedAsync(curve, stopping).ConfigureAwait(false))
            {
                return;
            }

            var report = await _update.UpdateAsync(curve, wholeHistory: false, stopping).ConfigureAwait(false);
            if (report.Failure is not null)
            {
                HostLog.RateCurveNotUpdated(_logger, curve, report.Failure);
                return;
            }

            HostLog.RateCurveUpdated(_logger, curve, report.AddedCount, report.RevisedCount, report.LastDay);
        }
        catch (Exception exception) when (!stopping.IsCancellationRequested)
        {
            // A file damaged or locked, or a failure of a plugin: the other curves and the Host go on.
            HostLog.RateCurveUpdateFailed(_logger, curve, exception);
        }
    }
}
