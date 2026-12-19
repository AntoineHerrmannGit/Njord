namespace Njord.Domain.Instruments.Terms;

/// <summary>No coupon: the bond is issued below par and repays its face value at maturity.</summary>
public sealed record ZeroCoupon : CouponTerms;
