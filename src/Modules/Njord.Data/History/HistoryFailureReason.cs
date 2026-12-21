namespace Njord.Data.History;

/// <summary>Why the history could not give the data asked for.</summary>
public enum HistoryFailureReason
{
    /// <summary>Some days are missing, and no provider serves the source of the series, e.g. a file import.</summary>
    NoProvider = 1,

    /// <summary>Some days are missing, and the provider failed to return them.</summary>
    ProviderFailed = 2,

    /// <summary>Some days were not known yet at the date of a reading as of the past.</summary>
    NotKnownAsOf = 3,
}
