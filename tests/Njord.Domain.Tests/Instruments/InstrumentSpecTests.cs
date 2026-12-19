using System.Runtime.CompilerServices;
using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments;

public sealed class InstrumentSpecTests
{
    [Fact]
    public void Spec_is_a_72_byte_struct_without_reference()
    {
        Assert.Equal(72, Unsafe.SizeOf<InstrumentSpec>());
        Assert.False(RuntimeHelpers.IsReferenceOrContainsReferences<InstrumentSpec>());
    }

    [Fact]
    public void Spec_exposes_every_field_it_is_built_with()
    {
        var spec = OptionSpec();

        Assert.Equal(Id, spec.Id);
        Assert.Equal(Nasdaq, spec.Venue);
        Assert.Equal(Usd, spec.Currency);
        Assert.Equal(AssetClass.Option, spec.AssetClass);
        Assert.Equal(QuoteConvention.Price, spec.Quotation);
        Assert.Equal(new TickTableId(3), spec.TickTable);
        Assert.Equal(Quantity.FromDecimal(1m), spec.LotSize);
        Assert.Equal(new Multiplier(100 * Multiplier.Scale), spec.Multiplier);
        Assert.Equal(Underlying, spec.Underlying);
        Assert.Equal(Price.FromDecimal(150m), spec.Strike);
        Assert.Equal(OptionRight.Put, spec.OptionRight);
        Assert.Equal(ExerciseStyle.American, spec.ExerciseStyle);
        Assert.Equal(Currency.None, spec.BaseCurrency);
        Assert.Equal(Currency.None, spec.QuoteCurrency);
    }

    [Fact]
    public void Spec_is_tradable_strictly_before_its_end_of_trading()
    {
        var spec = OptionSpec();

        Assert.True(spec.IsTradableAt(new Timestamp(9_999)));
        Assert.False(spec.IsTradableAt(new Timestamp(10_000)));
    }

    [Fact]
    public void Exposure_uses_the_spec_multiplier()
    {
        var exposure = OptionSpec().ExposureOf(Price.FromDecimal(2.5m), Quantity.FromDecimal(3m));

        Assert.Equal(750m, exposure.ToDecimal());
    }

    private static InstrumentSpec OptionSpec()
        => new(
            Id, Nasdaq, Usd, AssetClass.Option, QuoteConvention.Price, new TickTableId(3), new TradingCalendarId(2),
            Quantity.FromDecimal(1m),
            new Multiplier(100 * Multiplier.Scale), new Timestamp(10_000), Underlying, Price.FromDecimal(150m), OptionRight.Put,
            ExerciseStyle.American, Currency.None, Currency.None);
}
