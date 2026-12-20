using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>
/// The subscriptions of every client, and the routing of a frame to them. An event or a reply goes to every matching
/// subscription; a command or a request goes to exactly one, chosen in turn, so that several workers share the load.
/// Routing walks an immutable <see cref="RoutingIndex"/>, one lookup per topic segment, without lock or allocation;
/// subscribing, rare, builds a new index under a lock and publishes it.
/// </summary>
internal sealed class RoutingTable
{
    private readonly Lock _gate = new();
    private RouteEntry[] _entries = [];
    private RoutingIndex _index = RoutingIndex.Empty;
    private ulong _turn;

    #region Subscriptions

    public void Add(IFrameReceiver receiver, SubscriptionRoute route)
    {
        lock (_gate)
        {
            _entries = [.. _entries, new RouteEntry(receiver, route)];
            Publish();
        }
    }

    public void Remove(IFrameReceiver receiver, long subscriptionId)
    {
        lock (_gate)
        {
            var kept = new List<RouteEntry>(_entries.Length);
            foreach (var entry in _entries)
            {
                var isRemoved = entry.Receiver == receiver && entry.Route.Id == subscriptionId;
                if (!isRemoved)
                {
                    kept.Add(entry);
                }
            }

            _entries = [.. kept];
            Publish();
        }
    }

    public void RemoveAll(IFrameReceiver receiver)
    {
        lock (_gate)
        {
            var kept = new List<RouteEntry>(_entries.Length);
            foreach (var entry in _entries)
            {
                if (entry.Receiver != receiver)
                {
                    kept.Add(entry);
                }
            }

            _entries = [.. kept];
            Publish();
        }
    }

    /// <summary>The subscription <paramref name="subscriptionId"/> of <paramref name="receiver"/>; null if it has none such.</summary>
    public SubscriptionRoute? Find(IFrameReceiver receiver, long subscriptionId)
    {
        var entries = Volatile.Read(ref _entries);
        foreach (var entry in entries)
        {
            if (entry.Receiver == receiver && entry.Route.Id == subscriptionId)
            {
                return entry.Route;
            }
        }

        return null;
    }

    private void Publish()
        => Volatile.Write(ref _index, RoutingIndex.Build(_entries));

    #endregion

    #region Routing

    /// <summary>Delivers <paramref name="frame"/> to the matching subscriptions; returns how many received it.</summary>
    public int Route(BusFrame frame)
    {
        var index = Volatile.Read(ref _index);
        var envelope = frame.Envelope;
        var isForOne = envelope.Kind == MessageKind.Command || envelope.Kind == MessageKind.Request;
        if (isForOne)
        {
            return RouteToOne(index, frame);
        }

        var broadcast = new BroadcastVisitor(frame);
        index.Visit(envelope, ref broadcast);
        return broadcast.Delivered;
    }

    private int RouteToOne(RoutingIndex index, BusFrame frame)
    {
        var envelope = frame.Envelope;
        var candidates = new CandidateCountVisitor();
        index.Visit(envelope, ref candidates);
        if (candidates.Count == 0)
        {
            return 0;
        }

        var position = (int)((Interlocked.Increment(ref _turn) - 1) % (ulong)candidates.Count);
        var delivery = new ChosenDeliveryVisitor(frame, position);
        index.Visit(envelope, ref delivery);
        return delivery.Delivered;
    }

    #endregion
}
