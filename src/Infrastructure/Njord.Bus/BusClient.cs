using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Protocol;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus;

/// <summary>
/// The bus of one process, connected to a router. Serializes messages into frames, numbers events by topic under its
/// own producer identity, delivers received frames to local subscriptions, which catch up the events they missed, and
/// matches replies to the commands and requests waiting for them through a private inbox topic.
/// </summary>
public sealed class BusClient : IMessageBus, IFrameReceiver, IAsyncDisposable
{
    private const long InboxSubscriptionId = 0;

    /// <summary>
    /// How long a stopping subscription may take to process the messages already queued; past it, they are dropped.
    /// </summary>
    private static readonly TimeSpan _drainTimeout = TimeSpan.FromSeconds(5);

    private IBusConnection _connection = null!;
    private readonly IClock _clock;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BusClient> _logger;
    private readonly BusTopic _inbox = new($"_inbox.{Guid.NewGuid():N}");

    /// <summary>The identity of this client as a producer of events, kept across its reconnections.</summary>
    private readonly Guid _producer = Guid.CreateVersion7();
    private readonly ConcurrentDictionary<long, LocalSubscription> _subscriptions = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<BusFrame>> _pendingReplies = new();
    private readonly CommandDeduplicator _deduplicator;
    private ConnectionWatch _watch = null!;
    private readonly Dictionary<BusTopic, long> _sequences = [];
    private readonly Lock _sequencesGate = new();
    private long _lastSubscriptionId = InboxSubscriptionId;

    private BusClient(IClock clock, TimeProvider timeProvider, ILogger<BusClient> logger, CommandDeduplicationLimits deduplication)
    {
        _clock = clock;
        _timeProvider = timeProvider;
        _logger = logger;
        _deduplicator = new CommandDeduplicator(deduplication, timeProvider);
    }

    /// <summary>Connects a client to a router.</summary>
    /// <param name="connector">The router: in memory, or the router of the Host over a socket.</param>
    /// <param name="clock">Timestamps the messages sent.</param>
    /// <param name="timeProvider">Measures the timeouts of commands and requests.</param>
    /// <param name="logger">Logs the failures of handlers and responders.</param>
    /// <param name="cancellationToken">Cancels the connection.</param>
    public static Task<BusClient> ConnectAsync(
        IBusConnector connector, IClock clock, TimeProvider timeProvider, ILogger<BusClient> logger, CancellationToken cancellationToken)
        => ConnectAsync(connector, clock, timeProvider, logger, CommandDeduplicationLimits.Default, cancellationToken);

    /// <summary>Connects a client to a router, with its own memory of the commands it handled.</summary>
    /// <param name="connector">The router: in memory, or the router of the Host over a socket.</param>
    /// <param name="clock">Timestamps the messages sent.</param>
    /// <param name="timeProvider">Measures the timeouts of commands and requests, and the memory of the commands handled.</param>
    /// <param name="logger">Logs the failures of handlers and responders.</param>
    /// <param name="deduplication">How long the commands handled are remembered, to handle a copy sent again only once.</param>
    /// <param name="cancellationToken">Cancels the connection.</param>
    /// <exception cref="ArgumentException"><paramref name="deduplication"/> holds inconsistent values.</exception>
    public static async Task<BusClient> ConnectAsync(
        IBusConnector connector,
        IClock clock,
        TimeProvider timeProvider,
        ILogger<BusClient> logger,
        CommandDeduplicationLimits deduplication,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connector);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(deduplication);
        deduplication.Validate();
        var client = new BusClient(clock, timeProvider, logger, deduplication);
        client._connection = await connector.ConnectAsync(client, cancellationToken).ConfigureAwait(false);
        client._watch = new ConnectionWatch(client._connection.State);
        client._connection.StateChanged += client.OnConnectionStateChanged;
        var inbox = new SubscriptionRoute(InboxSubscriptionId, TopicPattern.Exactly(client._inbox), MessageKind.Reply, MessageTypeId.None);
        client._connection.Subscribe(inbox);
        return client;
    }

    /// <inheritdoc/>
    public event EventHandler<BusConnectionStateChangedEventArgs>? ConnectionStateChanged;

    /// <inheritdoc/>
    public BusConnectionState ConnectionState
        => _connection.State;

    /// <inheritdoc/>
    public event EventHandler<BusGapDetectedEventArgs>? GapDetected;

    /// <summary>
    /// Holds the subscriptions back once the connection is lost, catches them up once reconnected, and relays the
    /// changes of the connection as changes of this client.
    /// </summary>
    private void OnConnectionStateChanged(object? sender, BusConnectionStateChangedEventArgs change)
    {
        _watch.OnStateChanged(change.State, change.Reason);
        if (change.State == BusConnectionState.Reconnecting)
        {
            foreach (var subscription in _subscriptions.Values)
            {
                subscription.OnConnectionLost();
            }
        }
        else if (change.State == BusConnectionState.Connected)
        {
            foreach (var subscription in _subscriptions.Values)
            {
                _ = Task.Run(() => CatchUpAsync(subscription));
            }
        }

        ConnectionStateChanged?.Invoke(this, change);
    }

    /// <inheritdoc/>
    public ValueTask FlushAsync(CancellationToken cancellationToken)
        => _connection.FlushAsync(cancellationToken);

    #region Event publication

    /// <inheritdoc/>
    public ValueTask PublishAsync<TMessage>(BusTopic topic, TMessage message, CancellationToken cancellationToken)
        where TMessage : IBusMessage<TMessage>
    {
        var envelope = BusEnvelope.Event(TMessage.MessageType, topic, _producer, NextSequence(topic), _clock.Now);
        return _connection.SendAsync(new BusFrame(envelope, Serialize(message)), cancellationToken);
    }

    /// <inheritdoc/>
    public IAsyncDisposable Subscribe<TMessage>(TopicPattern pattern, DeliveryMode mode, BusHandler<TMessage> handler)
        where TMessage : IBusMessage<TMessage>
        => Subscribe(pattern, new SubscriptionOptions { Mode = mode }, handler);

    /// <inheritdoc/>
    public IAsyncDisposable Subscribe<TMessage>(TopicPattern pattern, SubscriptionOptions options, BusHandler<TMessage> handler)
        where TMessage : IBusMessage<TMessage>
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(handler);
        options.Validate();
        return AddSubscription(pattern, MessageKind.Event, TMessage.MessageType, options, async (frame, cancellationToken) =>
        {
            var envelope = frame.Envelope;
            try
            {
                var message = BusPayload.Read<TMessage>(frame.Payload.Span);
                await handler(message, ContextOf(envelope), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                BusClientLog.HandlerFailed(_logger, pattern.ToString(), envelope.Topic.ToString(), exception);
            }
        });
    }

    private long NextSequence(BusTopic topic)
    {
        lock (_sequencesGate)
        {
            _sequences.TryGetValue(topic, out var last);
            _sequences[topic] = last + 1;
            return last + 1;
        }
    }

    #endregion

    #region Requests and commands

    /// <inheritdoc/>
    public Task<RequestResult<TReply>> RequestAsync<TRequest, TReply>(BusTopic topic, TRequest request, TimeSpan timeout, CancellationToken cancellationToken)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>
        => AskAsync<TRequest, TReply>(MessageKind.Request, topic, request, timeout, cancellationToken);

    /// <inheritdoc/>
    public IAsyncDisposable Respond<TRequest, TReply>(TopicPattern pattern, BusResponder<TRequest, TReply> responder)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>
        => AddResponder(pattern, MessageKind.Request, responder);

    /// <inheritdoc/>
    public Task<RequestResult<CommandAcknowledgement>> SendAsync<TCommand>(BusTopic topic, TCommand command, TimeSpan timeout, CancellationToken cancellationToken)
        where TCommand : IBusMessage<TCommand>
        => AskAsync<TCommand, CommandAcknowledgement>(MessageKind.Command, topic, command, timeout, cancellationToken);

    /// <inheritdoc/>
    public IAsyncDisposable Handle<TCommand>(TopicPattern pattern, BusResponder<TCommand, CommandAcknowledgement> handler)
        where TCommand : IBusMessage<TCommand>
        => AddResponder(pattern, MessageKind.Command, handler);

    /// <summary>
    /// Sends a command or a request and waits for its reply, within <paramref name="timeout"/>. Waits for the
    /// connection when it is lost, and sends the message again, with the same identifier, when the connection it was
    /// sent on is lost before the reply: a command is then acknowledged once by its handler (docs/04-protocole-bus.md
    /// §9.10).
    /// </summary>
    private async Task<RequestResult<TReply>> AskAsync<TMessage, TReply>(
        MessageKind kind, BusTopic topic, TMessage message, TimeSpan timeout, CancellationToken cancellationToken)
        where TMessage : IBusMessage<TMessage>
        where TReply : IBusMessage<TReply>
    {
        var messageId = Guid.CreateVersion7();
        var envelope = kind == MessageKind.Command
            ? BusEnvelope.Command(TMessage.MessageType, topic, messageId, _inbox, _clock.Now)
            : BusEnvelope.Request(TMessage.MessageType, topic, messageId, _inbox, _clock.Now);
        var frame = new BusFrame(envelope, Serialize(message));
        var pending = new TaskCompletionSource<BusFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingReplies[messageId] = pending;
        using var expiry = new CancellationTokenSource(timeout, _timeProvider);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, expiry.Token);
        try
        {
            var reply = await SendUntilRepliedAsync(frame, pending.Task, waiting.Token).ConfigureAwait(false);
            return ReadReply<TReply>(reply, topic);
        }
        catch (OperationCanceledException) when (expiry.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new RequestResult<TReply>(ReplyStatus.TimedOut, $"No reply on '{topic}' within {timeout}.");
        }
        finally
        {
            _pendingReplies.TryRemove(messageId, out _);
        }
    }

    /// <summary>Sends <paramref name="frame"/>, and again on each connection lost before <paramref name="reply"/> arrives.</summary>
    /// <exception cref="BusDisconnectedException">The connection is refused or closed for good.</exception>
    private async Task<BusFrame> SendUntilRepliedAsync(BusFrame frame, Task<BusFrame> reply, CancellationToken cancellationToken)
    {
        var isFirstSend = true;
        while (true)
        {
            await _watch.Connected.WaitAsync(cancellationToken).ConfigureAwait(false);
            var lost = _watch.Lost;
            if (!isFirstSend)
            {
                BusClientLog.SentAgain(_logger, frame.Envelope.Kind, frame.Envelope.Topic);
            }

            isFirstSend = false;
            try
            {
                await _connection.SendAsync(frame, cancellationToken).ConfigureAwait(false);
            }
            catch (BusDisconnectedException)
            {
                // Lost just now: sent again once reconnected, unless the connection is refused or closed for good.
                await lost.WaitAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            var first = await Task.WhenAny(reply, lost).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (first == reply)
            {
                return await reply.ConfigureAwait(false);
            }
        }
    }

    private RequestResult<TReply> ReadReply<TReply>(BusFrame reply, BusTopic topic)
        where TReply : IBusMessage<TReply>
    {
        var messageType = reply.Envelope.MessageType;
        try
        {
            if (messageType == ReplyFailure.MessageType)
            {
                var failure = BusPayload.Read<ReplyFailure>(reply.Payload.Span);
                return new RequestResult<TReply>(failure.Status, failure.Error);
            }

            if (messageType == TReply.MessageType)
            {
                return new RequestResult<TReply>(BusPayload.Read<TReply>(reply.Payload.Span));
            }

            return new RequestResult<TReply>(ReplyStatus.Failed, $"Unexpected reply type {messageType} on '{topic}'.");
        }
        catch (InvalidDataException exception)
        {
            BusClientLog.InvalidReply(_logger, topic.ToString(), exception);
            return new RequestResult<TReply>(ReplyStatus.Failed, $"Invalid reply on '{topic}': {exception.Message}");
        }
    }

    private SubscriptionHandle AddResponder<TRequest, TReply>(TopicPattern pattern, MessageKind kind, BusResponder<TRequest, TReply> responder)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>
    {
        ArgumentNullException.ThrowIfNull(responder);
        return AddSubscription(pattern, kind, TRequest.MessageType, new SubscriptionOptions(), async (frame, cancellationToken) =>
        {
            var reply = kind == MessageKind.Command
                ? await AnswerOnceAsync(frame, pattern, responder, cancellationToken).ConfigureAwait(false)
                : await AnswerAsync(frame, pattern, responder, cancellationToken).ConfigureAwait(false);
            try
            {
                await _connection.SendAsync(reply, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException)
            {
                // The router is gone: the asker sends its message again once reconnected, or learns it by its timeout.
                BusClientLog.ReplyNotSent(_logger, pattern.ToString(), exception);
            }
        });
    }

    /// <summary>
    /// Answers a command, unless a copy of it was already received: that copy's reply is then given again, once ready,
    /// without calling the handler.
    /// </summary>
    private async Task<BusFrame> AnswerOnceAsync<TRequest, TReply>(
        BusFrame frame, TopicPattern pattern, BusResponder<TRequest, TReply> responder, CancellationToken cancellationToken)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>
    {
        var messageId = frame.Envelope.MessageId;
        if (!_deduplicator.TryBegin(messageId, out var earlierReply))
        {
            BusClientLog.CommandReceivedAgain(_logger, frame.Envelope.Topic);
            return await earlierReply.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        var isAnswered = false;
        try
        {
            var reply = await AnswerAsync(frame, pattern, responder, cancellationToken).ConfigureAwait(false);
            _deduplicator.Complete(messageId, reply);
            isAnswered = true;
            return reply;
        }
        finally
        {
            if (!isAnswered)
            {
                _deduplicator.Abandon(messageId);
            }
        }
    }

    /// <summary>Calls the responder; its failure becomes a <see cref="ReplyFailure"/> for the asker.</summary>
    private async Task<BusFrame> AnswerAsync<TRequest, TReply>(
        BusFrame frame, TopicPattern pattern, BusResponder<TRequest, TReply> responder, CancellationToken cancellationToken)
        where TRequest : IBusMessage<TRequest>
        where TReply : IBusMessage<TReply>
    {
        var envelope = frame.Envelope;
        try
        {
            var request = BusPayload.Read<TRequest>(frame.Payload.Span);
            var answer = await responder(request, ContextOf(envelope), cancellationToken).ConfigureAwait(false);
            return ReplyFrame(envelope, answer);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            BusClientLog.ResponderFailed(_logger, pattern.ToString(), envelope.Topic.ToString(), exception);
            return ReplyFrame(envelope, new ReplyFailure(ReplyStatus.Failed, exception.Message));
        }
    }

    private BusFrame ReplyFrame<TReply>(BusEnvelope question, TReply answer)
        where TReply : IBusMessage<TReply>
    {
        var envelope = BusEnvelope.Reply(TReply.MessageType, question.ReplyTo, question.MessageId, _clock.Now);
        return new BusFrame(envelope, Serialize(answer));
    }

    #endregion

    #region Reception

    /// <inheritdoc/>
    void IFrameReceiver.Deliver(BusFrame frame, long subscriptionId)
    {
        if (subscriptionId == InboxSubscriptionId)
        {
            if (_pendingReplies.TryRemove(frame.Envelope.CorrelationId, out var pending))
            {
                pending.TrySetResult(frame);
            }

            return;
        }

        if (_subscriptions.TryGetValue(subscriptionId, out var subscription))
        {
            var isAccepted = subscription.Accept(frame);
            var isQuestion = frame.Envelope.Kind == MessageKind.Command || frame.Envelope.Kind == MessageKind.Request;
            if (!isAccepted && isQuestion)
            {
                _ = RefuseAsBusyAsync(frame.Envelope);
            }
        }
    }

    /// <summary>Answers at once a command or a request its handler had no room for: it was never handled.</summary>
    private async Task RefuseAsBusyAsync(BusEnvelope question)
    {
        BusClientLog.RefusedBusy(_logger, question.Kind, question.Topic);
        var failure = new ReplyFailure(ReplyStatus.Busy, $"The handler of '{question.Topic}' is busy: too many messages wait for it.");
        try
        {
            await _connection.SendAsync(ReplyFrame(question, failure), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException)
        {
            // The router is gone: the asker sends its message again once reconnected, or learns it by its timeout.
            BusClientLog.ReplyNotSent(_logger, question.Topic.ToString(), exception);
        }
    }

    private SubscriptionHandle AddSubscription(
        TopicPattern pattern, MessageKind kind, MessageTypeId messageType, SubscriptionOptions options, Func<BusFrame, CancellationToken, ValueTask> handle)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var route = new SubscriptionRoute(Interlocked.Increment(ref _lastSubscriptionId), pattern, kind, messageType);
        _subscriptions[route.Id] = new LocalSubscription(
            route,
            options,
            _clock.Now,
            handle,
            GapHandlerOf(pattern, options.OnGap),
            AskReplay,
            () => BusClientLog.SubscriptionFellBehind(_logger, pattern.ToString(), options.MaximumQueuedMessages));
        _connection.Subscribe(route);
        return new SubscriptionHandle(this, route.Id);
    }

    private static MessageContext ContextOf(BusEnvelope envelope)
        => new(envelope.Topic, envelope.SentAt, envelope.Sequence, envelope.Producer, envelope.MessageId);

    private static ReadOnlyMemory<byte> Serialize<TMessage>(TMessage message)
        where TMessage : IBusMessage<TMessage>
    {
        var payload = new byte[BusPayload.GetSize(message)];
        BusPayload.Write(payload, message);
        return payload;
    }

    #endregion

    #region Catch-up

    /// <summary>Reconnected: asks the router for what the subscription missed while the connection was lost.</summary>
    private async Task CatchUpAsync(LocalSubscription subscription)
    {
        var request = subscription.BeginCatchUp();
        if (request == null)
        {
            return;
        }

        try
        {
            var gaps = await _connection.ReplayAsync(request, CancellationToken.None).ConfigureAwait(false);
            subscription.CompleteCatchUp(gaps);
        }
        catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException)
        {
            // Lost again, or closing: the next reconnection catches up again.
        }
    }

    /// <summary>A jump in the sequence numbers of one source: asks the router for the events in between.</summary>
    private void AskReplay(LocalSubscription subscription, ProducerTopic source, long lastSequence)
        => _ = Task.Run(async () =>
        {
            var request = new ReplayRequest(subscription.Route.Id, subscription.Since, OnlyListed: true, [new ReplayPosition(source, lastSequence)]);
            try
            {
                var gaps = await _connection.ReplayAsync(request, CancellationToken.None).ConfigureAwait(false);
                subscription.CompleteReplay(source, gaps);
            }
            catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException)
            {
                // Lost, or closing: the catch-up of the reconnection covers this source.
                subscription.AbandonReplay(source);
            }
        });

    /// <summary>Logs a gap, raises <see cref="GapDetected"/>, then calls the gap handler of the subscription, if any.</summary>
    private Func<BusGap, CancellationToken, ValueTask> GapHandlerOf(TopicPattern pattern, BusGapHandler? onGap)
        => async (gap, cancellationToken) =>
        {
            BusClientLog.GapDetected(_logger, pattern.ToString(), gap);
            try
            {
                GapDetected?.Invoke(this, new BusGapDetectedEventArgs(pattern, gap));
                if (onGap != null)
                {
                    await onGap(gap, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                BusClientLog.GapHandlerFailed(_logger, pattern.ToString(), exception);
            }
        };

    #endregion

    #region Graceful shutdown

    /// <summary>
    /// Stops the process's use of the bus without losing what was already routed to it: unsubscribes every
    /// subscription, waits until the router has taken it into account, lets the handlers process the messages already
    /// queued (within a few seconds), then disconnects and cancels the commands and requests still waiting.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await StopSubscriptionsAsync([.. _subscriptions.Keys]).ConfigureAwait(false);
        await _connection.DisposeAsync().ConfigureAwait(false);
        _connection.StateChanged -= OnConnectionStateChanged;

        foreach (var pending in _pendingReplies.Values)
        {
            pending.TrySetCanceled();
        }
    }

    internal Task UnsubscribeAsync(long subscriptionId)
        => StopSubscriptionsAsync([subscriptionId]);

    /// <summary>Unsubscribe, flush, then drain: the order that loses no message already routed to the subscriptions.</summary>
    private async Task StopSubscriptionsAsync(IReadOnlyList<long> subscriptionIds)
    {
        // 1. The router stops routing to these subscriptions: commands go to the other handlers from now on.
        foreach (var id in subscriptionIds)
        {
            _connection.Unsubscribe(id);
        }

        // 2. Once the router has processed it, nothing more arrives for them.
        await FlushBeforeStoppingAsync().ConfigureAwait(false);

        // 3. The handlers process what was queued before, then stop.
        var stops = new List<Task<bool>>();
        var stopped = new List<LocalSubscription>();
        foreach (var id in subscriptionIds)
        {
            if (_subscriptions.TryRemove(id, out var subscription))
            {
                stops.Add(subscription.StopAsync(_drainTimeout, _timeProvider));
                stopped.Add(subscription);
            }
        }

        var drained = await Task.WhenAll(stops).ConfigureAwait(false);
        for (var index = 0; index < drained.Length; index++)
        {
            if (!drained[index])
            {
                BusClientLog.SubscriptionNotDrained(_logger, stopped[index].Route.Pattern.ToString(), _drainTimeout);
            }

            stopped[index].Dispose();
        }
    }

    private async Task FlushBeforeStoppingAsync()
    {
        try
        {
            await _connection.FlushAsync(CancellationToken.None).AsTask().WaitAsync(_drainTimeout, _timeProvider).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException || exception is TimeoutException)
        {
            // The router is gone or does not answer: nothing more will arrive anyway, the subscriptions stop now.
            BusClientLog.FlushBeforeStoppingFailed(_logger, exception);
        }
    }

    #endregion
}
