namespace Njord.Contracts.Reference;

/// <summary>How an update of corporate actions ended.</summary>
public enum CorporateActionUpdateOutcome
{
    /// <summary>The source answered; what was missing was added.</summary>
    Succeeded = 1,

    /// <summary>The source had answered in the last day; it was not asked again.</summary>
    UpToDate = 2,

    /// <summary>The source could not answer; nothing changed.</summary>
    ProviderFailed = 3,

    /// <summary>The Host stopped before the end; nothing changed.</summary>
    Interrupted = 4,

    /// <summary>The Host failed unexpectedly; its log says why.</summary>
    Failed = 5,
}
