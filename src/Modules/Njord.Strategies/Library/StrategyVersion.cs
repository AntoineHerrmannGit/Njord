namespace Njord.Strategies.Library;

/// <summary>
/// The exact version of the code of a strategy: a fingerprint of its files and of the shared ones (STRAT-07). The same
/// files give the same version on every machine, and any change gives another.
/// </summary>
/// <param name="Fingerprint">64 hexadecimal digits, in lower case.</param>
public readonly record struct StrategyVersion(string Fingerprint)
{
    private const int ShortLength = 12;

    /// <summary>The first digits, enough to tell versions apart when reading.</summary>
    public override string ToString()
        => Fingerprint[..ShortLength];
}
