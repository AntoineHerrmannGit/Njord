using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>
/// Terms of a bond. They describe the contract only: coupon schedules, accrued interest and yields are computed by
/// pricing. Quoted in percent of par, a bond has a multiplier of face value / 100.
/// </summary>
public sealed record BondTerms : InstrumentTerms
{
    /// <summary>Creates bond terms.</summary>
    /// <exception cref="ArgumentException">Dates are inconsistent, or a field is missing, not set or out of range.</exception>
    public BondTerms(
        DateOnly issueDate,
        DateOnly maturityDate,
        decimal faceValue,
        CouponTerms coupon,
        DayCountConvention dayCount,
        BusinessDayConvention paymentAdjustment,
        int settlementDays,
        RedemptionType redemption,
        DateOnly? firstCouponDate = null)
    {
        if (maturityDate <= issueDate)
        {
            throw new ArgumentException($"A bond must mature after its issue ({issueDate} to {maturityDate}).", nameof(maturityDate));
        }

        if (firstCouponDate is not null && (firstCouponDate <= issueDate || firstCouponDate > maturityDate))
        {
            throw new ArgumentException(
                $"The first coupon date {firstCouponDate} must fall after the issue and by maturity.", nameof(firstCouponDate));
        }

        IssueDate = issueDate;
        MaturityDate = maturityDate;
        FaceValue = Guard.Positive(faceValue);
        Coupon = Guard.NotNull(coupon);
        DayCount = Guard.Defined(dayCount);
        PaymentAdjustment = Guard.Defined(paymentAdjustment);
        SettlementDays = Guard.NonNegative(settlementDays);
        Redemption = Guard.Defined(redemption);
        FirstCouponDate = firstCouponDate;
    }

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Bond;

    /// <summary>Issue date, from which interest accrues.</summary>
    public DateOnly IssueDate { get; }

    /// <summary>Maturity date, when the face value is repaid.</summary>
    public DateOnly MaturityDate { get; }

    /// <summary>Face value of one bond, e.g. 1 000.</summary>
    public decimal FaceValue { get; }

    /// <summary>Fixed, floating or zero coupon.</summary>
    public CouponTerms Coupon { get; }

    /// <summary>Day count for accrued interest.</summary>
    public DayCountConvention DayCount { get; }

    /// <summary>How payment dates falling on holidays are moved.</summary>
    public BusinessDayConvention PaymentAdjustment { get; }

    /// <summary>Business days between trade and settlement, e.g. 2 for T+2.</summary>
    public int SettlementDays { get; }

    /// <summary>How the face value is repaid.</summary>
    public RedemptionType Redemption { get; }

    /// <summary>Date of an irregular first coupon; null when the schedule is regular.</summary>
    public DateOnly? FirstCouponDate { get; }
}
