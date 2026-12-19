using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Conventions;
using Njord.Domain.Instruments.Terms;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments.Terms;

public sealed class RateTermsTests
{
    private static readonly Tenor _tenYears = new(10, TenorUnit.Year);

    [Fact]
    public void Repo_accepts_general_and_specific_collateral()
    {
        var gc = new RepoTerms(Tenor.Overnight, new GeneralCollateral("EUR-GOVT"), RepoType.TriParty, DayCountConvention.Act360, 0);
        var special = new RepoTerms(
            new Tenor(1, TenorUnit.Week), new SpecificCollateral(Underlying), RepoType.Classic, DayCountConvention.Act360, 2);

        Assert.Equal(AssetClass.Repo, gc.AssetClass);
        Assert.IsType<SpecificCollateral>(special.Collateral);
    }

    [Fact]
    public void Invalid_repo_terms_are_rejected()
    {
        var gc = new GeneralCollateral("EUR-GOVT");

        Assert.Throws<ArgumentException>(() => new RepoTerms(default, gc, RepoType.Classic, DayCountConvention.Act360, 0));
        Assert.Throws<ArgumentNullException>(() => new RepoTerms(Tenor.Overnight, null!, RepoType.Classic, DayCountConvention.Act360, 0));
        Assert.Throws<ArgumentException>(() => new RepoTerms(Tenor.Overnight, gc, RepoType.None, DayCountConvention.Act360, 0));
        Assert.Throws<ArgumentException>(() => new GeneralCollateral(" "));
        Assert.Throws<ArgumentException>(() => new SpecificCollateral(InstrumentId.None));
    }

    [Fact]
    public void Single_currency_swaps_cover_irs_ois_and_basis()
    {
        var irs = TenYearEurSwap();
        var ois = new SwapTerms(_tenYears, EurFixedLeg(), EstrLeg(), 2, NotionalExchange.None);
        var basis = new SwapTerms(_tenYears, EuriborLeg(), EstrLeg(), 2, NotionalExchange.None);

        Assert.Equal(AssetClass.Swap, irs.AssetClass);
        Assert.False(irs.IsCrossCurrency);
        Assert.Equal(RateCompounding.CompoundedInArrears, ((FloatingLeg)ois.ReceiveLeg).Compounding);
        Assert.IsType<FloatingLeg>(basis.PayLeg);
    }

    [Fact]
    public void Cross_currency_swap_exchanges_its_notionals()
    {
        var xccy = new SwapTerms(_tenYears, EstrLeg(), SofrLeg(), 2, NotionalExchange.InitialAndFinal);

        Assert.True(xccy.IsCrossCurrency);
        Assert.Throws<ArgumentException>(() => new SwapTerms(_tenYears, EstrLeg(), SofrLeg(), 2, NotionalExchange.None));
        Assert.Throws<ArgumentException>(() => new SwapTerms(_tenYears, EurFixedLeg(), EstrLeg(), 2, NotionalExchange.InitialAndFinal));
    }

    [Fact]
    public void Invalid_swap_terms_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new SwapTerms(default, EurFixedLeg(), EstrLeg(), 2, NotionalExchange.None));
        Assert.Throws<ArgumentNullException>(() => new SwapTerms(_tenYears, null!, EstrLeg(), 2, NotionalExchange.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SwapTerms(_tenYears, EurFixedLeg(), EstrLeg(), -1, NotionalExchange.None));
        Assert.Throws<ArgumentException>(() => new SwapTerms(_tenYears, EurFixedLeg(), EstrLeg(), 2, (NotionalExchange)7));
    }

    [Fact]
    public void Floating_leg_index_must_be_in_the_leg_currency()
    {
        Assert.Throws<ArgumentException>(
            () => new FloatingLeg(
                Usd, CouponFrequency.Quarterly, DayCountConvention.Act360, BusinessDayConvention.ModifiedFollowing, Estr, 0m,
                RateCompounding.CompoundedInArrears));
        Assert.Throws<ArgumentException>(
            () => new FloatingLeg(
                Eur, CouponFrequency.Quarterly, DayCountConvention.Act360, BusinessDayConvention.ModifiedFollowing, Estr, 0m,
                RateCompounding.None));
        Assert.Throws<ArgumentException>(
            () => new FixedLeg(
                Currency.None, CouponFrequency.Annual, DayCountConvention.Thirty360European, BusinessDayConvention.ModifiedFollowing));
    }

    [Fact]
    public void Swaption_is_european_on_a_standard_swap()
    {
        var oneYear = new Tenor(1, TenorUnit.Year);
        var swaption = new SwaptionTerms(
            oneYear, TenYearEurSwap(), SwaptionType.Receiver, ExerciseStyle.European, SwaptionSettlement.CashParYield);

        Assert.Equal(AssetClass.Swaption, swaption.AssetClass);
        Assert.Throws<ArgumentException>(
            () => new SwaptionTerms(oneYear, TenYearEurSwap(), SwaptionType.Payer, ExerciseStyle.American, SwaptionSettlement.Physical));
        Assert.Throws<ArgumentException>(
            () => new SwaptionTerms(default, TenYearEurSwap(), SwaptionType.Payer, ExerciseStyle.European, SwaptionSettlement.Physical));
        Assert.Throws<ArgumentNullException>(
            () => new SwaptionTerms(oneYear, null!, SwaptionType.Payer, ExerciseStyle.European, SwaptionSettlement.Physical));
        Assert.Throws<ArgumentException>(
            () => new SwaptionTerms(oneYear, TenYearEurSwap(), SwaptionType.None, ExerciseStyle.European, SwaptionSettlement.Physical));
    }
}
