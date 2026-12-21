using Microsoft.Extensions.Logging;
using Njord.Bus.Routing;
using Njord.Domain.Time;

namespace Njord.Bus;

/// <summary>Connects clients to one router, with the clock, the time and the logger of the process.</summary>
internal sealed class BusClientFactory : IBusClientFactory
{
    private readonly IBusConnector _connector;
    private readonly IClock _clock;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BusClient> _logger;

    public BusClientFactory(IBusConnector connector, IClock clock, TimeProvider timeProvider, ILogger<BusClient> logger)
    {
        _connector = connector;
        _clock = clock;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task<BusClient> ConnectAsync(CancellationToken cancellationToken)
        => BusClient.ConnectAsync(_connector, _clock, _timeProvider, _logger, cancellationToken);
}
