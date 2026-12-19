using System.Diagnostics.CodeAnalysis;
using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;
using static Njord.Engine.Tests.Instruments.EngineSamples;

namespace Njord.Engine.Tests.Instruments;

public sealed class InstrumentSpecCompilerTests
{
    [Fact]
    public void Share_compiles_with_its_common_fields_and_empty_specific_fields()
    {
        Assert.True(Compile(Share(5), out var spec, out var rejection));

        Assert.Null(rejection);
        Assert.Equal(new InstrumentId(5), spec.Id);
        Assert.Equal(AssetClass.Equity, spec.AssetClass);
        Assert.Equal(Multiplier.One, spec.Multiplier);
        Assert.Equal(Timestamp.MaxValue, spec.TradableUntil);
        Assert.Equal(InstrumentId.None, spec.Underlying);
        Assert.False(spec.Strike.IsDefined);
        Assert.Equal(OptionRight.None, spec.OptionRight);
    }

    [Fact]
    public void Option_compiles_with_its_option_fields()
    {
        var option = new Instrument(
            new InstrumentId(6), "Call", Nasdaq, Usd, QuoteConvention.Price, Listing, Rules(100m),
            new OptionTerms(
                new InstrumentId(5), OptionRight.Call, Price.FromDecimal(150m), ExerciseStyle.American, new DateOnly(2027, 3, 19),
                SettlementMethod.Physical));

        Assert.True(Compile(option, out var spec, out _));

        Assert.Equal(new InstrumentId(5), spec.Underlying);
        Assert.Equal(Price.FromDecimal(150m), spec.Strike);
        Assert.Equal(OptionRight.Call, spec.OptionRight);
        Assert.Equal(ExerciseStyle.American, spec.ExerciseStyle);
        Assert.Equal(At(2027, 3, 20), spec.TradableUntil);
        Assert.Equal(new Multiplier(100 * Multiplier.Scale), spec.Multiplier);
    }

    [Fact]
    public void Fx_pair_compiles_with_its_currencies()
    {
        var eurUsd = new Instrument(
            new InstrumentId(7), "EUR/USD", new Venue("XOFF"), Usd, QuoteConvention.Price, Listing, Rules(), new FxTerms(Eur, Usd));

        Assert.True(Compile(eurUsd, out var spec, out _));

        Assert.Equal(Eur, spec.BaseCurrency);
        Assert.Equal(Usd, spec.QuoteCurrency);
    }

    [Fact]
    public void Future_trades_until_the_end_of_its_last_trading_day_or_its_delisting()
    {
        Assert.True(Compile(Future(8, new DateOnly(2027, 3, 19)), out var future, out _));
        var delistedEarly = Share(9, listing: new ValidityPeriod(Timestamp.UnixEpoch, At(2026, 6, 1)));
        Assert.True(Compile(delistedEarly, out var share, out _));

        Assert.Equal(At(2027, 3, 20), future.TradableUntil);
        Assert.Equal(new InstrumentId(1), future.Underlying);
        Assert.Equal(At(2026, 6, 1), share.TradableUntil);
    }

    [Fact]
    public void Future_with_a_calendar_trades_until_the_close_of_its_last_trading_day()
    {
        var calendars = new TradingCalendarCatalog();
        var friday = Future(12, new DateOnly(2026, 12, 18), calendar: ChicagoFutures());
        var onHoliday = Future(13, new DateOnly(2026, 12, 25), calendar: ChicagoFutures());

        Assert.True(InstrumentSpecCompiler.TryCompile(friday, new TickTableCatalog(), calendars, out var fridaySpec, out _));
        Assert.True(InstrumentSpecCompiler.TryCompile(onHoliday, new TickTableCatalog(), calendars, out var holidaySpec, out _));

        // 16:00 in Chicago is 22:00 UTC; a last trading date on Christmas moves back to Thursday 24th.
        Assert.Equal(At(2026, 12, 18, 22, 0), fridaySpec.TradableUntil);
        Assert.Equal(At(2026, 12, 24, 22, 0), holidaySpec.TradableUntil);
        Assert.Equal(new TradingCalendarId(0), fridaySpec.Calendar);
        Assert.Equal(fridaySpec.Calendar, holidaySpec.Calendar);
    }

    [Fact]
    public void Instrument_without_calendar_trades_continuously()
    {
        Assert.True(Compile(Share(14), out var spec, out _));

        Assert.True(spec.Calendar.IsContinuous);
    }

    [Fact]
    public void Instrument_without_trading_rules_is_rejected_without_exception()
    {
        Assert.False(Compile(ResearchShare(10), out _, out var rejection));

        Assert.Equal(InstrumentRejectionReason.NotTradable, rejection.Reason);
        Assert.Equal(new InstrumentId(10), rejection.Instrument);
        Assert.Equal("Research share 10", rejection.InstrumentName);
    }

    [Fact]
    public void Multiplier_finer_than_its_fixed_point_form_is_rejected()
    {
        Assert.False(Compile(Share(11, Rules(0.0000001m)), out _, out var rejection));

        Assert.Equal(InstrumentRejectionReason.UnsupportedMultiplier, rejection.Reason);
    }

    private static bool Compile(Instrument instrument, out InstrumentSpec spec, [NotNullWhen(false)] out InstrumentRejection? rejection)
        => InstrumentSpecCompiler.TryCompile(instrument, new TickTableCatalog(), new TradingCalendarCatalog(), out spec, out rejection);
}
