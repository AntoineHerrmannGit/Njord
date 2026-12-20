using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>
/// The subscriptions of every client, and the routing of a frame to them. An event or a reply goes to every matching
/// subscription; a command or a request goes to exactly one, chosen in turn, so that several workers share the load.
/// Routing reads an immutable snapshot without lock or allocation; subscribing replaces the snapshot.
/// </summary>
internal sealed class RoutingTable
{
    private readonly Lock _gate = new();
    private RouteEntry[] _entries = [];
    private ulong _turn;

    #region Subscriptions

    public void Add(IFrameReceiver receiver, SubscriptionRoute route)
    {
        lock (_gate)
        {
            _entries = [.. _entries, new RouteEntry(receiver, route)];
        }
    }

    public void Remove(IFrameReceiver receiver, long subscriptionId)
    {
        lock (_gate)
        {
            _entries = _entries
                .Where(entry => entry.Receiver != receiver || entry.Route.Id != subscriptionId)
                .ToArray();
        }
    }

    public void RemoveAll(IFrameReceiver receiver)
    {
        lock (_gate)
        {
            _entries = _entries.Where(entry => entry.Receiver != receiver).ToArray();
        }
    }

    #endregion

    #region Routing

    /// <summary>Delivers <paramref name="frame"/> to the matching subscriptions; returns how many received it.</summary>
    public int Route(BusFrame frame)
    {
        var entries = Volatile.Read(ref _entries);
        var envelope = frame.Envelope;
        var isForOne = envelope.Kind == MessageKind.Command || envelope.Kind == MessageKind.Request;
        if (isForOne)
        {
            return RouteToOne(entries, frame);
        }

        var delivered = 0;
        foreach (var entry in entries)
        {
            if (entry.Route.Accepts(envelope))
            {
                entry.Receiver.Deliver(frame, entry.Route.Id);
                delivered++;
            }
        }

        return delivered;
    }

    private int RouteToOne(RouteEntry[] entries, BusFrame frame)
    {
        var envelope = frame.Envelope;
        var candidates = 0;
        foreach (var entry in entries)
        {
            if (entry.Route.Accepts(envelope))
            {
                candidates++;
            }
        }

        if (candidates == 0)
        {
            return 0;
        }

        var chosen = (int)((Interlocked.Increment(ref _turn) - 1) % (ulong)candidates);
        foreach (var entry in entries)
        {
            if (!entry.Route.Accepts(envelope))
            {
                continue;
            }

            if (chosen == 0)
            {
                entry.Receiver.Deliver(frame, entry.Route.Id);
                return 1;
            }

            chosen--;
        }

        return 0;
    }

    #endregion
}
