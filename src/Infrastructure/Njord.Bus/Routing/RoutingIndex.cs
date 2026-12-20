using Njord.Bus.Frames;
using Njord.Serialization;

namespace Njord.Bus.Routing;

/// <summary>
/// An immutable snapshot of the subscriptions, ready for routing: one topic tree per kind and type of message, and
/// per kind one tree for the subscriptions to any type. Built again whenever the subscriptions change.
/// </summary>
internal sealed class RoutingIndex
{
    private readonly Dictionary<RouteKey, TopicTreeNode> _trees;

    private RoutingIndex(Dictionary<RouteKey, TopicTreeNode> trees)
    {
        _trees = trees;
    }

    /// <summary>The index without any subscription.</summary>
    public static RoutingIndex Empty { get; } = Build([]);

    /// <summary>Builds the index of <paramref name="entries"/>.</summary>
    public static RoutingIndex Build(IReadOnlyList<RouteEntry> entries)
    {
        var trees = new Dictionary<RouteKey, TopicTreeNode>();
        foreach (var entry in entries)
        {
            var route = entry.Route;
            var key = new RouteKey(route.Kind, route.MessageType);
            if (!trees.TryGetValue(key, out var tree))
            {
                tree = new TopicTreeNode();
                trees.Add(key, tree);
            }

            tree.Add(route.Pattern.Segments, entry);
        }

        return new RoutingIndex(trees);
    }

    /// <summary>
    /// Visits each subscription <paramref name="envelope"/> is for, once, always in the same order for a given index.
    /// Returns false when the visitor stopped the walk. Does not allocate.
    /// </summary>
    public bool Visit<TVisitor>(in BusEnvelope envelope, ref TVisitor visitor)
        where TVisitor : struct, IRouteVisitor
    {
        var topic = envelope.Topic.ToString().AsSpan();

        var hasType = envelope.MessageType != MessageTypeId.None;
        if (hasType && _trees.TryGetValue(new RouteKey(envelope.Kind, envelope.MessageType), out var typedTree))
        {
            var shouldContinue = typedTree.Visit(topic, ref visitor);
            if (!shouldContinue)
            {
                return false;
            }
        }

        if (_trees.TryGetValue(new RouteKey(envelope.Kind, MessageTypeId.None), out var anyTypeTree))
        {
            return anyTypeTree.Visit(topic, ref visitor);
        }

        return true;
    }
}
