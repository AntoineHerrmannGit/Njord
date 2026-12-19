namespace Njord.Domain.Instruments;

/// <summary>
/// A trading venue, identified by its ISO 10383 market identifier code (MIC), e.g. <c>XNAS</c> or <c>XPAR</c>. Stored as
/// a 4-byte integer: comparison is an integer comparison and no string is held, so it is safe on the hot path.
/// </summary>
public readonly record struct Venue
{
    private const int CodeLength = 4;

    private readonly uint _code;

    /// <summary>Creates a venue from its MIC.</summary>
    /// <exception cref="ArgumentException"><paramref name="mic"/> is not four upper-case letters or digits.</exception>
    public Venue(string mic)
        => _code = AsciiCode.TryPack(mic, CodeLength, allowDigits: true, out var code)
            ? code
            : throw new ArgumentException($"'{mic}' is not a market identifier code (four upper-case letters or digits).", nameof(mic));

    private Venue(uint code)
        => _code = code;

    /// <summary>No venue: the default value.</summary>
    public static Venue None
        => default;

    /// <summary>False for <see cref="None"/>.</summary>
    public bool IsDefined
        => _code != 0;

    /// <summary>Parses a MIC; false if it is not four upper-case letters or digits.</summary>
    public static bool TryParse(ReadOnlySpan<char> mic, out Venue venue)
    {
        var parsed = AsciiCode.TryPack(mic, CodeLength, allowDigits: true, out var code);
        venue = new Venue(code);
        return parsed;
    }

    /// <summary>The MIC, e.g. <c>XNAS</c>; <c>None</c> when undefined.</summary>
    public override string ToString()
        => IsDefined ? AsciiCode.Unpack(_code, CodeLength) : nameof(None);
}
