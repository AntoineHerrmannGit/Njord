using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Conventions;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments.Terms;

public sealed class ListedTermsTests
{
    private static readonly DateOnly _expiry = new(2027, 3, 19);

    [Fact]
    public void Each_terms_record_declares_its_asset_class()
    {
        Assert.Equal(AssetClass.Equity, new EquityTerms(EquityKind.Etf).AssetClass);
        Assert.Equal(AssetClass.Index, new IndexTerms(IndexReturnType.TotalReturn).AssetClass);
        Assert.Equal(
            AssetClass.Future, new FutureTerms("ES", new ContractMonth(2027, 3), _expiry, SettlementMethod.Cash, Underlying).AssetClass);
        Assert.Equal(AssetClass.Option, Option().AssetClass);
        Assert.Equal(AssetClass.Fx, new FxTerms(Eur, Usd).AssetClass);
    }

    [Fact]
    public void Unset_kinds_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new EquityTerms(EquityKind.None));
        Assert.Throws<ArgumentException>(() => new IndexTerms(IndexReturnType.None));
    }

    [Fact]
    public void Commodity_future_has_no_underlying_instrument()
    {
        var crude = new FutureTerms("CL", new ContractMonth(2027, 2), new DateOnly(2027, 1, 20), SettlementMethod.Physical, null);

        Assert.Null(crude.Underlying);
        Assert.Equal("2027-02", crude.ContractMonth.ToString());
    }

    [Fact]
    public void Invalid_future_terms_are_rejected()
    {
        var month = new ContractMonth(2027, 3);

        Assert.Throws<ArgumentException>(() => new FutureTerms("E S", month, _expiry, SettlementMethod.Cash, null));
        Assert.Throws<ArgumentException>(() => new FutureTerms("ES", default, _expiry, SettlementMethod.Cash, null));
        Assert.Throws<ArgumentException>(() => new FutureTerms("ES", month, _expiry, SettlementMethod.None, null));
        Assert.Throws<ArgumentException>(() => new FutureTerms("ES", month, _expiry, SettlementMethod.Cash, InstrumentId.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContractMonth(2027, 13));
    }

    [Fact]
    public void Invalid_option_terms_are_rejected()
    {
        var strike = Price.FromDecimal(100m);

        Assert.Throws<ArgumentException>(
            () => new OptionTerms(InstrumentId.None, OptionRight.Call, strike, ExerciseStyle.European, _expiry, SettlementMethod.Cash));
        Assert.Throws<ArgumentException>(
            () => new OptionTerms(Underlying, OptionRight.None, strike, ExerciseStyle.European, _expiry, SettlementMethod.Cash));
        Assert.Throws<ArgumentException>(
            () => new OptionTerms(Underlying, OptionRight.Put, Price.Undefined, ExerciseStyle.European, _expiry, SettlementMethod.Cash));
        Assert.Throws<ArgumentException>(
            () => new OptionTerms(Underlying, OptionRight.Put, strike, ExerciseStyle.None, _expiry, SettlementMethod.Cash));
    }

    [Fact]
    public void Fx_spot_and_forward_are_distinguished_by_tenor()
    {
        Assert.True(new FxTerms(Eur, Usd).IsSpot);
        Assert.False(new FxTerms(Eur, Usd, new Tenor(3, TenorUnit.Month)).IsSpot);
    }

    [Fact]
    public void Invalid_fx_terms_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new FxTerms(Eur, Eur));
        Assert.Throws<ArgumentException>(() => new FxTerms(Currency.None, Usd));
        Assert.Throws<ArgumentException>(() => new FxTerms(Eur, Usd, default(Tenor)));
    }

    private static OptionTerms Option()
        => new(Underlying, OptionRight.Call, Price.FromDecimal(100m), ExerciseStyle.American, _expiry, SettlementMethod.Physical);
}
