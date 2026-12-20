namespace Njord.Bus.Topics;

/// <summary>
/// A family of topics a subscription listens to. Segments match literally, except two wildcards: <c>*</c> matches
/// exactly one segment, and <c>&gt;</c>, only as the last segment, matches one or more remaining segments.
/// <c>md.quote.*</c> matches <c>md.quote.1842</c>; <c>backtest.&gt;</c> matches <c>backtest.7f3a.progress</c>.
/// </summary>
public sealed class TopicPattern : IEquatable<TopicPattern>
{
    /// <summary>The wildcard segment that matches exactly one segment.</summary>
    internal const string AnySegment = "*";

    /// <summary>The wildcard last segment that matches one or more remaining segments.</summary>
    internal const string AnyRemainder = ">";

    private readonly string _text;
    private readonly string[] _segments;

    /// <summary>Creates a pattern.</summary>
    /// <exception cref="ArgumentException"><paramref name="text"/> is not a valid pattern.</exception>
    public TopicPattern(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var segments = text.Split('.');
        if (text.Length > BusTopic.MaximumLength || !AreValid(segments))
        {
            throw new ArgumentException(
                $"'{text}' is not a valid topic pattern: topic segments, '*' for one segment, '>' as the last segment for the rest.",
                nameof(text));
        }

        _text = text;
        _segments = segments;
    }

    /// <summary>The pattern that matches exactly <paramref name="topic"/>.</summary>
    public static TopicPattern Exactly(BusTopic topic)
        => new(topic.ToString());

    /// <summary>True when the pattern has no wildcard.</summary>
    public bool IsExact
        => !_segments.Contains(AnySegment) && !_segments.Contains(AnyRemainder);

    /// <summary>The segments of the pattern, wildcards included, for the routing tree.</summary>
    internal ReadOnlySpan<string> Segments
        => _segments;

    /// <summary>True when <paramref name="topic"/> belongs to the family. Does not allocate.</summary>
    public bool Matches(BusTopic topic)
    {
        var remaining = topic.ToString().AsSpan();
        foreach (var segment in _segments)
        {
            if (segment == AnyRemainder)
            {
                return !remaining.IsEmpty;
            }

            if (remaining.IsEmpty)
            {
                return false;
            }

            var separator = remaining.IndexOf('.');
            var current = separator < 0 ? remaining : remaining[..separator];
            remaining = separator < 0 ? ReadOnlySpan<char>.Empty : remaining[(separator + 1)..];
            if (segment != AnySegment && !current.SequenceEqual(segment))
            {
                return false;
            }
        }

        return remaining.IsEmpty;
    }

    /// <inheritdoc/>
    public bool Equals(TopicPattern? other)
        => other is not null && other._text == _text;

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => Equals(obj as TopicPattern);

    /// <inheritdoc/>
    public override int GetHashCode()
        => _text.GetHashCode(StringComparison.Ordinal);

    /// <summary>The pattern text, e.g. <c>md.quote.*</c>.</summary>
    public override string ToString()
        => _text;

    private static bool AreValid(string[] segments)
    {
        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];
            var isLast = index == segments.Length - 1;
            if (segment == AnyRemainder)
            {
                if (!isLast)
                {
                    return false;
                }

                continue;
            }

            if (segment == AnySegment)
            {
                continue;
            }

            if (segment.Length == 0 || !segment.All(BusTopic.IsSegmentCharacter))
            {
                return false;
            }
        }

        return true;
    }
}
