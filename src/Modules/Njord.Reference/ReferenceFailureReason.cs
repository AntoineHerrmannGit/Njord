namespace Njord.Reference;

/// <summary>Why a provider could not describe what was asked.</summary>
public enum ReferenceFailureReason
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>The provider knows no such instrument or family.</summary>
    NotFound = 1,

    /// <summary>The provider does not cover this class of instruments, or the plan does not include it.</summary>
    NotCovered = 2,

    /// <summary>The provider refused the credentials, or there are none.</summary>
    Unauthorized = 3,

    /// <summary>The provider could not be reached, failed to answer, or answered what Njord cannot read.</summary>
    Unavailable = 4,
}
