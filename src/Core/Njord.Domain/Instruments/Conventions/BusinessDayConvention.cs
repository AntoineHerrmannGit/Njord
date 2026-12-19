namespace Njord.Domain.Instruments.Conventions;

/// <summary>How a date falling on a non-business day of the calendar is moved.</summary>
public enum BusinessDayConvention
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Not moved.</summary>
    Unadjusted = 1,

    /// <summary>Next business day.</summary>
    Following = 2,

    /// <summary>Next business day, unless it falls in the next month: then the previous one.</summary>
    ModifiedFollowing = 3,

    /// <summary>Previous business day.</summary>
    Preceding = 4,
}
