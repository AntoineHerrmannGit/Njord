namespace Njord.Analytics.Indicators;

/// <summary>What an indicator reads in a bar.</summary>
public enum BarInput
{
    /// <summary>Price of the last trade.</summary>
    Close = 0,

    /// <summary>Price of the first trade.</summary>
    Open = 1,

    /// <summary>Highest price.</summary>
    High = 2,

    /// <summary>Lowest price.</summary>
    Low = 3,

    /// <summary>Middle of the highest and the lowest prices.</summary>
    Middle = 4,

    /// <summary>Average of the highest, the lowest and the last prices.</summary>
    Typical = 5,

    /// <summary>Quantity traded.</summary>
    Volume = 6,
}
