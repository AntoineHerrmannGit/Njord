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
    ValueTask FlushAsync(CancellationToken cancellationToken);

    /// <summary>Publishes an event to every subscription whose pattern matches <paramref name="topic"/>.</summary>
    ValueTask PublishAsync<TMessage>(BusTopic topic, TMessage message, CancellationToken cancellationToken)
        where TMessage : IBusMessage<TMessage>;

    /// <summary>Subscribes <paramref name="handler"/> to the events of type <typeparamref name="TMessage"/> on <paramref name="pattern"/>.</summary>
    /// <returns>The subscription; disposing it unsubscribes.</returns>
    IAsyncDisposable Subscribe<TMessage>(TopicPattern pattern, DeliveryMode mode, BusHandler<TMessage> handler)
        where TMessage : IBusMessage<TMessage>;

    /// <summary>Sends a request to one responder of <paramref name="topic"/> and waits for its reply.</summary>
    Task<RequestResult<TReply>> RequestAsync<TRequest, TReply>(BusTopic topic, TRequest request, TimeSpan timeout, CancellationToken cancellationToken)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>;

    /// <summary>Answers the requests of type <typeparamref name="TRequest"/> sent on <paramref name="pattern"/>.</summary>
    /// <returns>The responder; disposing it stops answering.</returns>
    IAsyncDisposable Respond<TRequest, TReply>(TopicPattern pattern, BusResponder<TRequest, TReply> responder)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>;

    /// <summary>Sends a command to one handler of <paramref name="topic"/> and waits for its acknowledgement.</summary>
    Task<RequestResult<CommandAcknowledgement>> SendAsync<TCommand>(BusTopic topic, TCommand command, TimeSpan timeout, CancellationToken cancellationToken)
        where TCommand : IBusMessage<TCommand>;

    /// <summary>Handles the commands of type <typeparamref name="TCommand"/> sent on <paramref name="pattern"/>.</summary>
    /// <returns>The handler; disposing it stops handling.</returns>
    IAsyncDisposable Handle<TCommand>(TopicPattern pattern, BusResponder<TCommand, CommandAcknowledgement> handler)
        where TCommand : IBusMessage<TCommand>;
}
