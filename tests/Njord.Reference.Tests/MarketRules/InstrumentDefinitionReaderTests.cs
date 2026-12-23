using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Reference.MarketRules;

namespace Njord.Reference.Tests.MarketRules;

public sealed class InstrumentDefinitionReaderTests
{
    private static readonly DateOnly _today = new(2026, 12, 22);

    private readonly Dictionary<string, string?> _settings = new()
    {
        ["MarketRules:shares:Symbols:0"] = "EQ:*.US",
        ["MarketRules:shares:Venue"] = "XNYS",
        ["MarketRules:shares:Currency"] = "USD",
        ["MarketRules:shares:Ticks:1"] = "0.01",
        ["MarketRules:shares:Ticks:0"] = "0.0001",
        ["MarketRules:shares:Lot"] = "1",
        ["MarketRules:shares:Multiplier"] = "1",
        ["MarketRules:shares:Calendar"] = "NY",
        ["Calendars:NY:TimeZone"] = "America/New_York",
        ["Calendars:NY:Sessions:0"] = "09:30-16:00",
        ["Calendars:NY:Holidays:2026-12-25"] = "Christmas",
        ["Calendars:NY:EarlyCloses:2026-12-24"] = "13:00",
    };

    [Fact]
    public async Task Share_gets_the_rules_and_the_calendar_of_its_market()
    {
        var definition = await ReadAsync("EQ:META.US", ReferenceSamples.Meta(1));

        var share = definition.Instrument!;
        Assert.Equal(("Meta Platforms", "USD", "XNYS"), (share.Name, share.Currency.ToString(), share.Venue.ToString()));
        Assert.Equal(new EquityTerms(EquityKind.CommonStock), share.Terms);
        Assert.Equal(0.0001m, TickAt(share, 0.5m));
        Assert.Equal(0.01m, TickAt(share, 250m));
        var calendar = share.Trading!.Calendar!;
        Assert.False(calendar.IsTradingDay(new DateOnly(2026, 12, 25)));
        Assert.Equal("13:00", calendar.ScheduleOn(new DateOnly(2026, 12, 24)).Sessions[0].Close.ToString("HH:mm", null));
    }

    [Fact]
    public async Task Exception_for_one_instrument_only_changes_what_it_states()
    {
        _settings["MarketRules:meta:Symbols:0"] = "EQ:META.US";
        _settings["MarketRules:meta:Lot"] = "100";

        var share = (await ReadAsync("EQ:META.US", ReferenceSamples.Meta(1))).Instrument!;

        Assert.Equal(Quantity.FromDecimal(100m), share.Trading!.LotSize);
        Assert.Equal(0.01m, TickAt(share, 250m));
    }

    [Fact]
    public async Task Missing_settings_are_all_told()
    {
        _settings.Remove("MarketRules:shares:Lot");
        _settings.Remove("MarketRules:shares:Calendar");

        var definition = await ReadAsync("EQ:META.US", ReferenceSamples.Meta(1));

        Assert.Equal("The market rules of EQ:META.US do not give: Lot, Calendar.", definition.Rejection);
    }

    [Theory]
    [InlineData("EQ:MSFT.US", "import it first")]
    [InlineData("ETF:SPY.US", "No market rule covers ETF:SPY.US")]
    public async Task Instrument_unknown_or_without_rule_is_refused(string symbol, string reason)
    {
        var definition = await ReadAsync(symbol, ReferenceSamples.Entry(1, "SPDR S&P 500", "ETF:SPY.US"));

        Assert.Null(definition.Instrument);
        Assert.Contains(reason, definition.Rejection, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Option_needs_its_underlying_in_the_reference()
    {
        AddDerivativeRule("OPT:*.US.*");
        _settings["MarketRules:derivative:Exercise"] = "American";
        var option = ReferenceSamples.Entry(1, "Meta call", "OPT:META.US.2027-01-15.C.700");

        var orphan = await ReadAsync("OPT:META.US.2027-01-15.C.700", option);
        var defined = await ReadAsync("OPT:META.US.2027-01-15.C.700", option, ReferenceSamples.Meta(2));

        Assert.Contains("import EQ:META.US or ETF:META.US first", orphan.Rejection, StringComparison.Ordinal);
        Assert.Equal(
            new OptionTerms(new InstrumentId(2), OptionRight.Call, Price.FromDecimal(700m), ExerciseStyle.American, new DateOnly(2027, 1, 15), SettlementMethod.Physical),
            defined.Instrument!.Terms);
    }

    [Fact]
    public async Task Future_whose_last_trading_day_is_unknown_is_refused()
    {
        AddDerivativeRule("FUT:CL.*");

        var definition = await ReadAsync("FUT:CL.2027-03", ReferenceSamples.Entry(1, "Crude oil", "FUT:CL.2027-03", ReferenceSamples.AtMassive("CLH7")));

        Assert.Contains("last trading day of FUT:CL.2027-03 is unknown", definition.Rejection, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("MarketRules:other:Symbols:0", "EQ:*.US", "equally precisely")]
    [InlineData("MarketRules:shares:Calendar", "PARIS", "no calendar Njord:Reference:Calendars:PARIS")]
    [InlineData("MarketRules:shares:Ticks:0", "0", "cannot be read")]
    [InlineData("MarketRules:shares:Venue", "NYSE1", "cannot be read")]
    [InlineData("Calendars:NY:Sessions:0", "9h30-16h", "'9h30-16h' is not a session")]
    [InlineData("Calendars:NY:TimeZone", "America/Nowhere", "Unknown time zone")]
    [InlineData("Calendars:NY:Holidays:25/12/2026", "Christmas", "'25/12/2026' is not a day")]
    public async Task Wrong_configuration_is_told_with_its_setting(string setting, string value, string message)
    {
        _settings[setting] = value;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync("EQ:META.US", ReferenceSamples.Meta(1)));

        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    private static decimal TickAt(Instrument instrument, decimal price)
    {
        Assert.True(instrument.Trading!.TickTable.TryGetTick(Price.FromDecimal(price), out var tick));
        return tick.Increment.ToDecimal();
    }

    private void AddDerivativeRule(string pattern)
    {
        _settings["MarketRules:derivative:Symbols:0"] = pattern;
        _settings["MarketRules:derivative:Venue"] = "XCBO";
        _settings["MarketRules:derivative:Currency"] = "USD";
        _settings["MarketRules:derivative:Ticks:0"] = "0.01";
        _settings["MarketRules:derivative:Lot"] = "1";
        _settings["MarketRules:derivative:Multiplier"] = "100";
        _settings["MarketRules:derivative:Calendar"] = "NY";
        _settings["MarketRules:derivative:Settlement"] = "Physical";
    }

    private async Task<InstrumentDefinition> ReadAsync(string symbol, params InstrumentEntry[] entries)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(_settings).Build();
        await using var container = new ServiceCollection()
            .AddSingleton<IReferenceDataStore>(new InMemoryReferenceDataStore(entries))
            .AddSingleton<InstrumentReference>()
            .AddMarketRules(configuration)
            .BuildServiceProvider();
        return await container.GetRequiredService<InstrumentDefinitionReader>().ReadAsync(NjordSymbol.Parse(symbol), _today, TestContext.Current.CancellationToken);
    }
}
