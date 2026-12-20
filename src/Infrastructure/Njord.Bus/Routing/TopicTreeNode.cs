using Njord.Bus.Topics;

namespace Njord.Bus.Routing;

/// <summary>
/// A node of the routing tree: one level per topic segment. A subscription sits on the node where its pattern ends,
/// so that matching a topic costs one lookup per segment, whatever the number of subscriptions. A tree is built once,
/// then only read, by any number of threads: a change of subscriptions builds a new tree.
/// </summary>
internal sealed class TopicTreeNode
{
    private const char Separator = '.';

    private readonly Dictionary<string, TopicTreeNode> _children = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TopicTreeNode>.AlternateLookup<ReadOnlySpan<char>> _childrenBySegment;
    private readonly List<RouteEntry> _endingHere = [];
    private readonly List<RouteEntry> _takingTheRest = [];
    private TopicTreeNode? _anySegmentChild;

    public TopicTreeNode()
    {
        _childrenBySegment = _children.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    /// <summary>Places <paramref name="entry"/> at the end of the path of <paramref name="segments"/>. Building only.</summary>
    public void Add(ReadOnlySpan<string> segments, RouteEntry entry)
    {
        var node = this;
        foreach (var segment in segments)
        {
            if (segment == TopicPattern.AnyRemainder)
            {
                node._takingTheRest.Add(entry);
                return;
            }

            if (segment == TopicPattern.AnySegment)
            {
                node._anySegmentChild ??= new TopicTreeNode();
                node = node._anySegmentChild;
                continue;
            }

            if (!node._children.TryGetValue(segment, out var child))
            {
                child = new TopicTreeNode();
                node._children.Add(segment, child);
            }

            node = child;
        }

        node._endingHere.Add(entry);
    }

    /// <summary>
    /// Visits the subscriptions whose pattern matches <paramref name="remainingTopic"/>, the part of the topic below
    /// this node. Returns false when the visitor stopped the walk. Does not allocate.
    /// </summary>
    public bool Visit<TVisitor>(ReadOnlySpan<char> remainingTopic, ref TVisitor visitor)
        where TVisitor : struct, IRouteVisitor
    {
        if (remainingTopic.IsEmpty)
        {
            return VisitAll(_endingHere, ref visitor);
        }

        // At least one segment remains: '>' placed here matches it.
        if (!VisitAll(_takingTheRest, ref visitor))
        {
            return false;
        }

        var separator = remainingTopic.IndexOf(Separator);
        var segment = separator < 0 ? remainingTopic : remainingTopic[..separator];
        var rest = separator < 0 ? ReadOnlySpan<char>.Empty : remainingTopic[(separator + 1)..];

        if (_childrenBySegment.TryGetValue(segment, out var child))
        {
            var shouldContinue = child.Visit(rest, ref visitor);
            if (!shouldContinue)
            {
                return false;
            }
        }

        if (_anySegmentChild != null)
        {
            return _anySegmentChild.Visit(rest, ref visitor);
        }

        return true;
    }

    private static bool VisitAll<TVisitor>(List<RouteEntry> entries, ref TVisitor visitor)
        where TVisitor : struct, IRouteVisitor
    {
        foreach (var entry in entries)
        {
            if (!visitor.Visit(entry))
            {
                return false;
            }
        }

        return true;
    }
}
