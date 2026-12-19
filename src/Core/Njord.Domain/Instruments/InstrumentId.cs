namespace Njord.Domain.Instruments;

/// <summary>
/// Internal identity of a tradable instrument: one security, on one venue, in one currency. A dense positive integer
/// allocated by the reference data, never reused, so it can index arrays on the hot path. External identifiers (ISIN,
/// ticker, vendor codes) are mapped to it by <see cref="IdentifierMapping"/>.
/// </summary>
/// <param name="Value">Positive identifier; zero means <see cref="None"/>.</param>
public readonly record struct InstrumentId(int Value)
{
    /// <summary>No instrument: the default value, so an uninitialised field or slot is detectable.</summary>
    public static InstrumentId None
        => default;

    /// <summary>True when the identifier was allocated by the reference data.</summary>
    public bool IsAssigned
        => Value > 0;

    /// <summary>The identifier prefixed with <c>#</c>, e.g. <c>#1842</c>.</summary>
    public override string ToString()
        => $"#{Value}";
}
