namespace Njord.Bus;

/// <summary>
/// Connects the clients of the bus of a process: each service that sends, handles or subscribes owns its client, and
/// disposes it when it stops.
/// </summary>
public interface IBusClientFactory
{
    /// <summary>Connects a new client to the router.</summary>
    Task<BusClient> ConnectAsync(CancellationToken cancellationToken);
}
