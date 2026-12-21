namespace Njord.Data.Sources;

/// <summary>Why a data provider did not return the data asked for: expected failures, not bugs.</summary>
public enum ProviderFailureReason
{
    /// <summary>The credentials are missing, wrong, or do not give access to the data.</summary>
    Unauthorized = 1,

    /// <summary>Too many calls: the provider asks to wait before calling again.</summary>
    RateLimited = 2,

    /// <summary>The provider does not offer this instrument or this type of data.</summary>
    NotCovered = 3,

    /// <summary>The provider cannot be reached, or failed to answer.</summary>
    Unavailable = 4,
}
