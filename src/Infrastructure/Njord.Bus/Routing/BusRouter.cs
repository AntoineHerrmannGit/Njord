using Njord.Bus.Frames;
using Njord.Bus.Protocol;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Routing;

/// <summary>
/// The router, whatever links the clients to it: keeps their subscriptions and routes their frames. A command or a
/// request nobody listens to is answered at once with <see cref="ReplyFailure"/>, so that its sender does not wait
/// for the timeout. Events are kept a while in a replay buffer, for the clients that missed some.
/// </summary>
internal sealed class BusRouter
{
    private readonly RoutingTable _table = new();
    private readonly IClock _clock;
    private readonly ReplayBuffer _replay;

    /// <summary>
    /// Creates a router; <paramref name="clock"/> timestamps the replies it sends itself and the events it records,
    /// within the bounds of <paramref name="replayLimits"/>.
    /// </summary>
    public BusRouter(IClock clock, BusReplayLimits replayLimits)
    {
        _clock = clock;
        _replay = new ReplayBuffer(replayLimits, clock.Now);
    }

    public void Subscribe(IFrameReceiver receiver, SubscriptionRoute route)
        => _table.Add(receiver, route);

    public void Unsubscribe(IFrameReceiver receiver, long subscriptionId)
        => _table.Remove(receiver, subscriptionId);

    public void Disconnect(IFrameReceiver receiver)
        => _table.RemoveAll(receiver);

    /// <summary>Routes <paramref name="frame"/>; a command or a request nobody listens to is answered at once.</summary>
    public void Dispatch(BusFrame frame)
    {
        // Recorded before it is routed: a replay collected meanwhile holds it at worst twice, never not at all.
        _replay.Record(frame, _clock.Now);
        var delivered = _table.Route(frame);
        var envelope = frame.Envelope;
        var isAsking = envelope.Kind == MessageKind.Command || envelope.Kind == MessageKind.Request;
        if (delivered == 0 && isAsking)
        {
            var failure = new ReplyFailure(ReplyStatus.NoResponder, $"No responder listens to '{envelope.Topic}'.");
            var payload = new byte[BusPayload.GetSize(failure)];
            BusPayload.Write(payload, failure);
            var reply = BusEnvelope.Reply(ReplyFailure.MessageType, envelope.ReplyTo, envelope.MessageId, _clock.Now);
            _table.Route(new BusFrame(reply, payload));
        }
    }

    /// <summary>
    /// The events of the replay buffer that the subscription <paramref name="request"/> names did not receive, and
    /// those gone for good; nothing for a subscription the router does not know.
    /// </summary>
    public ReplayOutcome Replay(IFrameReceiver receiver, ReplayRequest request)
    {
        var route = _table.Find(receiver, request.SubscriptionId);
        if (route == null || route.Kind != MessageKind.Event)
        {
            return ReplayOutcome.Nothing;
        }

        return _replay.Collect(route, request, _clock.Now);
    }
}
