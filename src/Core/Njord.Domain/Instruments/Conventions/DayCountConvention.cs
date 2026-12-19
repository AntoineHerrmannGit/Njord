namespace Njord.Domain.Instruments.Conventions;

/// <summary>How interest accrues between two dates: the fraction of a year a period counts for.</summary>
public enum DayCountConvention
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Actual days over 360: money markets, €STR, SOFR, Euribor.</summary>
    Act360 = 1,

    /// <summary>Actual days over 365: GBP and many other currencies.</summary>
    Act365Fixed = 2,

    /// <summary>Actual over actual, ISDA: swaps.</summary>
    ActActIsda = 3,

    /// <summary>Actual over actual, ICMA: government bonds.</summary>
    ActActIcma = 4,

    /// <summary>30/360 bond basis: US corporate bonds, USD swap fixed legs.</summary>
    Thirty360 = 5,

    /// <summary>30E/360 (Eurobond basis): EUR swap fixed legs.</summary>
    Thirty360European = 6,
}
