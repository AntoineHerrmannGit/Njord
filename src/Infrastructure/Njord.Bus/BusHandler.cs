namespace Njord.Bus;

/// <summary>Handles an event received by a subscription.</summary>
/// <typeparam name="TMessage">Type of the event.</typeparam>
public delegate ValueTask BusHandler<in TMessage>(TMessage message, MessageContext context, CancellationToken cancellationToken);
