namespace Njord.Reference;

/// <summary>What the import did with an instrument described by a provider.</summary>
public enum ImportOutcome
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>A new instrument was registered.</summary>
    Imported = 1,

    /// <summary>The instrument was known; identifiers of schemes it lacked were added, such as its code at the provider.</summary>
    Completed = 2,

    /// <summary>The instrument was known with all these identifiers; nothing changed.</summary>
    AlreadyKnown = 3,

    /// <summary>The description conflicts with the reference, such as a symbol held by another instrument; nothing changed.</summary>
    Refused = 4,
}
