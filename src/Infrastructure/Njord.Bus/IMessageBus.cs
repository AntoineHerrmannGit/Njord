using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Topics;
using Njord.Serialization;

namespace Njord.Bus;

/// <summary>
/// The bus as seen by the services of a process: events published to subscribers, requests answered by one responder,
/// commands acknowledged by one handler. Messages are serialized by their generated serializer; the bus itself only
/// routes bytes and never depends on the message types.
/// </summary>
public interface IMessageBus
{
    /// <summary>
    /// Completes once the router has processed everything this bus sent before, subscriptions included: from then on,
    /// the messages other processes send reach the new subscriptions. Used before announcing a service as ready.
    /// </summary>
    /// <exception cref="BusDisconnectedException">Not connected to the router at the moment: nothing was sent.</exception>
    ValueTask FlushAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Raised when the connection to the router changes state: lost and reconnecting, connected again, refused.
    /// Subscriptions survive a reconnection; events and flushes sent while not connected fail with a
    /// <see cref="BusDisconnectedException"/>, commands and requests wait for the connection.
    /// </summary>
    event EventHandler<BusConnectionStateChangedEventArgs>? ConnectionStateChanged;

    /// <summary>Where the connection to the router stands.</summary>
    BusConnectionState ConnectionState { get; }

    /// <summary>Publishes an event to every subscription whose pattern matches <paramref name="topic"/>.</summary>
    /// <exception cref="BusDisconnectedException">Not connected to the router at the moment: nothing was sent.</exception>
    ValueTask PublishAsync<TMessage>(BusTopic topic, TMessage message, CancellationToken cancellationToken)
        where TMessage : IBusMessage<TMessage>;

    /// <summary>
    /// Subscribes <paramref name="handler"/> to the events of type <typeparamref name="TMessage"/> on
    /// <paramref name="pattern"/>, catching up the events it misses by asking the router again.
    /// </summary>
    /// <returns>The subscription; disposing it unsubscribes.</returns>
    IAsyncDisposable Subscribe<TMessage>(TopicPattern pattern, DeliveryMode mode, BusHandler<TMessage> handler)
        where TMessage : IBusMessage<TMessage>;

    /// <summary>
    /// Subscribes <paramref name="handler"/> to the events of type <typeparamref name="TMessage"/> on
    /// <paramref name="pattern"/>, with its own catch-up strategy and gap handler.
    /// </summary>
    /// <returns>The subscription; disposing it unsubscribes.</returns>
    IAsyncDisposable Subscribe<TMessage>(TopicPattern pattern, SubscriptionOptions options, BusHandler<TMessage> handler)
        where TMessage : IBusMessage<TMessage>;

    /// <summary>
    /// Raised when a subscription of the process missed events for good, at its place in the flow of that
    /// subscription, before its own gap handler is called.
    /// </summary>
    event EventHandler<BusGapDetectedEventArgs>? GapDetected;

    /// <summary>
    /// Sends a request to one responder of <paramref name="topic"/> and waits for its reply, within
    /// <paramref name="timeout"/>: while the connection is lost, waits for it, and sends the request again if it was
    /// lost before the reply.
    /// </summary>
    /// <exception cref="BusDisconnectedException">The connection is refused or closed for good.</exception>
    Task<RequestResult<TReply>> RequestAsync<TRequest, TReply>(BusTopic topic, TRequest request, TimeSpan timeout, CancellationToken cancellationToken)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>;

    /// <summary>Answers the requests of type <typeparamref name="TRequest"/> sent on <paramref name="pattern"/>.</summary>
    /// <returns>The responder; disposing it stops answering.</returns>
    IAsyncDisposable Respond<TRequest, TReply>(TopicPattern pattern, BusResponder<TRequest, TReply> responder)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>;

    /// <summary>
    /// Sends a command to one handler of <paramref name="topic"/> and waits for its acknowledgement, within
    /// <paramref name="timeout"/>: while the connection is lost, waits for it, and sends the command again, with the
    /// same identifier, if it was lost before the acknowledgement. The handler executes it once.
    /// </summary>
    /// <exception cref="BusDisconnectedException">The connection is refused or closed for good.</exception>
    Task<RequestResult<CommandAcknowledgement>> SendAsync<TCommand>(BusTopic topic, TCommand command, TimeSpan timeout, CancellationToken cancellationToken)
        where TCommand : IBusMessage<TCommand>;

    /// <summary>Handles the commands of type <typeparamref name="TCommand"/> sent on <paramref name="pattern"/>.</summary>
    /// <returns>The handler; disposing it stops handling.</returns>
    IAsyncDisposable Handle<TCommand>(TopicPattern pattern, BusResponder<TCommand, CommandAcknowledgement> handler)
        where TCommand : IBusMessage<TCommand>;
}
