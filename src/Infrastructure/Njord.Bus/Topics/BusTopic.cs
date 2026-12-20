namespace Njord.Bus.Topics;

/// <summary>
/// The subject of a message, e.g. <c>md.quote.1842</c>: segments of ASCII letters, digits, <c>_</c> or <c>-</c>,
/// separated by dots, at most 255 characters. A topic names what a message is about, never who receives it.
/// </summary>
public readonly record struct BusTopic
{
    /// <summary>Maximum length of a topic, in characters: its length is written on one byte.</summary>
    public const int MaximumLength = 255;

    private const char Separator = '.';

    private readonly string? _value;

    /// <summary>Creates a topic.</summary>
    /// <exception cref="ArgumentException"><paramref name="value"/> is not a valid topic.</exception>
    public BusTopic(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException(
                $"'{value}' is not a valid topic: dot-separated segments of letters, digits, '_' or '-', at most {MaximumLength} characters.",
                nameof(value));
        }

        _value = value;
    }

    /// <summary>No topic: the default value.</summary>
    public static BusTopic None
        => default;

    /// <summary>False for <see cref="None"/>.</summary>
    public bool IsDefined
        => _value is not null;

    /// <summary>Creates a topic; false if <paramref name="value"/> is not valid.</summary>
    public static bool TryCreate(string? value, out BusTopic topic)
    {
        if (value is null || !IsValid(value))
        {
            topic = None;
            return false;
        }

        topic = new BusTopic(value);
        return true;
    }

    /// <summary>The topic with one more segment, e.g. <c>md.quote</c> then <c>1842</c> gives <c>md.quote.1842</c>.</summary>
    /// <exception cref="ArgumentException">The result is not a valid topic.</exception>
    public BusTopic Append(string segment)
        => new($"{_value}{Separator}{segment}");

    /// <summary>The topic text, empty for <see cref="None"/>.</summary>
    public override string ToString()
        => _value ?? string.Empty;

    /// <summary>True when <paramref name="text"/> is made of valid segments, with no wildcard.</summary>
    internal static bool IsValid(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty || text.Length > MaximumLength)
        {
            return false;
        }

        var segmentLength = 0;
        foreach (var character in text)
        {
            if (character == Separator)
            {
                if (segmentLength == 0)
                {
                    return false;
                }

                segmentLength = 0;
                continue;
            }

            if (!IsSegmentCharacter(character))
            {
                return false;
            }

            segmentLength++;
        }

        return segmentLength > 0;
    }

    /// <summary>True for the characters allowed inside a segment.</summary>
    internal static bool IsSegmentCharacter(char character)
        => char.IsAsciiLetterOrDigit(character) || character == '_' || character == '-';
}
