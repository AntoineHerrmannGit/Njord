namespace Njord.Contracts.History;

/// <summary>How a load of history ended.</summary>
public enum HistoryLoadOutcome
{
    /// <summary>Every day that had started is ready.</summary>
    Succeeded = 1,

    /// <summary>Some days are missing, and no provider serves the source.</summary>
    NoProvider = 2,

    /// <summary>Some days are missing, and the provider failed to return them.</summary>
    ProviderFailed = 3,

    /// <summary>The Host stopped before the end; the days already told ready stay ready.</summary>
    Interrupted = 4,

    /// <summary>The Host failed unexpectedly; its log says why.</summary>
    Failed = 5,
}
