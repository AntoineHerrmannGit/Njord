namespace Njord.Contracts.Reference;

/// <summary>How an import of instruments ended.</summary>
public enum InstrumentImportOutcome
{
    /// <summary>Every instrument described is in the reference.</summary>
    Succeeded = 1,

    /// <summary>Some instruments were refused; the others are in the reference.</summary>
    SomeRefused = 2,

    /// <summary>The provider could not describe what was asked; nothing changed.</summary>
    ProviderFailed = 3,

    /// <summary>The Host stopped before the end; nothing changed.</summary>
    Interrupted = 4,

    /// <summary>The Host failed unexpectedly; its log says why.</summary>
    Failed = 5,
}
