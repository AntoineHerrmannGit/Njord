using Njord.Domain.Instruments.Conventions;
using Njord.Domain.Instruments.Terms;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments.Terms;

public sealed class BondTermsTests
{
    private static readonly DateOnly _issue = new(2020, 5, 25);
    private static readonly DateOnly _maturity = new(2030, 5, 25);
    private static readonly FixedCoupon _coupon = new(0.025m, CouponFrequency.Annual);

    [Fact]
    public void Bond_accepts_fixed_floating_and_zero_coupons()
    {
        Assert.IsType<FixedCoupon>(Create(_coupon).Coupon);
        Assert.IsType<FloatingCoupon>(Create(new FloatingCoupon(Euribor6M, 0.0045m, CouponFrequency.SemiAnnual, 2)).Coupon);
        Assert.IsType<ZeroCoupon>(Create(new ZeroCoupon()).Coupon);
    }

    [Fact]
    public void Irregular_first_coupon_falls_between_issue_and_maturity()
    {
        Assert.Equal(new DateOnly(2021, 1, 15), Create(_coupon, new DateOnly(2021, 1, 15)).FirstCouponDate);
        Assert.Throws<ArgumentException>(() => Create(_coupon, _issue));
        Assert.Throws<ArgumentException>(() => Create(_coupon, _maturity.AddDays(1)));
    }

    [Fact]
    public void Invalid_bond_terms_are_rejected()
    {
        Assert.Throws<ArgumentException>(
            () => new BondTerms(
                _issue, _issue, 1_000m, _coupon, DayCountConvention.ActActIcma, BusinessDayConvention.Following, 2, RedemptionType.Bullet));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BondTerms(
                _issue, _maturity, 0m, _coupon, DayCountConvention.ActActIcma, BusinessDayConvention.Following, 2, RedemptionType.Bullet));
        Assert.Throws<ArgumentNullException>(
            () => new BondTerms(
                _issue, _maturity, 1_000m, null!, DayCountConvention.ActActIcma, BusinessDayConvention.Following, 2,
                RedemptionType.Bullet));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BondTerms(
                _issue, _maturity, 1_000m, _coupon, DayCountConvention.ActActIcma, BusinessDayConvention.Following, -1,
                RedemptionType.Bullet));
        Assert.Throws<ArgumentException>(
            () => new BondTerms(
                _issue, _maturity, 1_000m, _coupon, DayCountConvention.None, BusinessDayConvention.Following, 2, RedemptionType.Bullet));
    }

    [Fact]
    public void Invalid_coupons_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedCoupon(-0.01m, CouponFrequency.Annual));
        Assert.Throws<ArgumentException>(() => new FixedCoupon(0.02m, CouponFrequency.None));
        Assert.Throws<ArgumentNullException>(() => new FloatingCoupon(null!, 0m, CouponFrequency.Quarterly, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FloatingCoupon(Euribor6M, 0m, CouponFrequency.Quarterly, -1));
    }

    private static BondTerms Create(CouponTerms coupon, DateOnly? firstCouponDate = null)
        => new(
            _issue, _maturity, 1_000m, coupon, DayCountConvention.ActActIcma, BusinessDayConvention.Following, 2, RedemptionType.Bullet,
            firstCouponDate);
}
