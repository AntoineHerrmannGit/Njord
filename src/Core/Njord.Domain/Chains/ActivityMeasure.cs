namespace Njord.Domain.Chains;

/// <summary>Which daily activity of a contract an activity-based roll compares.</summary>
public enum ActivityMeasure
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Quantity traded during the day.</summary>
    Volume = 1,

    /// <summary>Contracts open at the end of the day.</summary>
    OpenInterest = 2,
}
