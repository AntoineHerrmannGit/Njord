namespace Njord.Reference;

/// <summary>
/// What a provider answered: the instruments it describes, with warnings on what it could not tell (such as a ticker
/// history it could not read), or why it could not answer.
/// </summary>
public sealed record ReferenceLookup
{
    private ReferenceLookup(IReadOnlyList<InstrumentDescription> descriptions, IReadOnlyList<string> warnings, ReferenceFailure? failure)
    {
        Descriptions = descriptions;
        Warnings = warnings;
        Failure = failure;
    }

    /// <summary>The instruments described; empty on failure.</summary>
    public IReadOnlyList<InstrumentDescription> Descriptions { get; }

    /// <summary>What the provider could not tell, for the user.</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Why the provider could not answer; null when it did.</summary>
    public ReferenceFailure? Failure { get; }

    /// <summary>The provider described <paramref name="descriptions"/>.</summary>
    public static ReferenceLookup Found(IReadOnlyList<InstrumentDescription> descriptions, IReadOnlyList<string> warnings)
        => new(descriptions, warnings, null);

    /// <summary>The provider could not answer.</summary>
    public static ReferenceLookup Failed(ReferenceFailureReason reason, string message)
        => new([], [], new ReferenceFailure(reason, message));
}
