namespace Njord.Domain.MarketData;

/// <summary>
/// Where market data comes from: a data provider such as <c>POLYGON</c>, or a local import. The data of two sources is
/// never merged, so the origin of every value stays known.
/// </summary>
public readonly record struct DataSource
{
    private const int MaxNameLength = 32;

    /// <summary>Creates a source.</summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> is not 1 to 32 upper-case letters, digits, <c>_</c> or <c>-</c>; the name is used in
    /// paths, so it must be safe on every file system.
    /// </exception>
    public DataSource(string name)
    {
        if (!IsValidName(name))
        {
            throw new ArgumentException(
                $"'{name}' is not a source name (1 to {MaxNameLength} upper-case letters, digits, '_' or '-').", nameof(name));
        }

        Name = name;
    }

    /// <summary>The source name.</summary>
    public string Name { get; }

    /// <summary>The source name.</summary>
    public override string ToString()
        => Name ?? string.Empty;

    /// <summary>True when <paramref name="name"/> can name a source: 1 to 32 upper-case letters, digits, <c>_</c> or <c>-</c>.</summary>
    public static bool IsValidName(string? name)
        => !string.IsNullOrEmpty(name) && name.Length <= MaxNameLength && name.All(IsAllowed);

    private static bool IsAllowed(char character)
        => char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character is '_' or '-';
}
