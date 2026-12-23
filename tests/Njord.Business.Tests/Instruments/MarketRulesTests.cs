using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;
using Njord.Host;
using Njord.Reference;
using Njord.Reference.MarketRules;

namespace Njord.Business.Tests.Instruments;

/// <summary>
/// A backtest trades an instrument under the rules of its market: Njord ships those of the main American markets, and the
/// user changes or completes them in the configuration.
/// </summary>
public sealed class MarketRulesTests : IDisposable
{
    private static readonly DateOnly _listing = new(2020, 1, 2);
    private static readonly DateOnly _today = new(2026, 12, 22);
    private static readonly DateOnly _lastTradingDay = new(2027, 3, 19);
    private static readonly string[] _desk =
    [
        "EQ:AAPL.US", "ETF:SPY.US", "IDX:SPX", "FX:EURUSD", "FX:USDJPY", "FUT:ES.2027-03",
        "OPT:AAPL.US.2027-01-15.C.250", "OPT:SPY.US.2027-01-15.P.600", "OPT:SPXW.2027-01-15.C.6000",
    ];

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-rules-").FullName;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Every_asset_class_of_the_desk_is_ready_to_trade_except_the_index()
    {
        // Given a desk with an instrument of each class, and the rules shipped with Njord
        using var host = BuildHost();
        var instruments = await DefineAsync(host, _desk);

        // When a backtest builds its tradable universe
        var universe = TradableUniverse.Build(instruments, _today, _today);

        // Then all can be traded but the index, which stays the underlying of its options
        var rejection = Assert.Single(universe.Rejections);
        Assert.Equal("IDX:SPX", rejection.InstrumentName);
        Assert.Equal(rejection.Instrument, Assert.IsType<OptionTerms>(instruments[^1].Terms).Underlying);

        // And each has the price increment and the value of a point of its market
        Assert.Equal((0.01m, 1m), RulesOf(instruments, "EQ:AAPL.US", 250m));
        Assert.Equal((0.00001m, 1m), RulesOf(instruments, "FX:EURUSD", 1.1m));
        Assert.Equal((0.001m, 1m), RulesOf(instruments, "FX:USDJPY", 150m));
        Assert.Equal((0.25m, 50m), RulesOf(instruments, "FUT:ES.2027-03", 6000m));
        Assert.Equal((0.10m, 100m), RulesOf(instruments, "OPT:AAPL.US.2027-01-15.C.250", 5m));
        Assert.Equal((0.01m, 100m), RulesOf(instruments, "OPT:SPY.US.2027-01-15.P.600", 5m));
        Assert.Equal((0.05m, 100m), RulesOf(instruments, "OPT:SPXW.2027-01-15.C.6000", 2m));
    }

    [Fact]
    public async Task Each_market_opens_on_its_own_hours_and_a_future_stops_on_its_last_trading_day()
    {
        // Given a share and a future on the S&P 500 whose last trading day is March 19th, 2027
        using var host = BuildHost();
        var instruments = await DefineAsync(host, _desk);
        var universe = TradableUniverse.Build(instruments, new DateOnly(2026, 12, 21), new DateOnly(2027, 3, 31));

        // Then only the future trades at 3:00 in New York, and only the share is closed after 13:00 on Christmas Eve
        Assert.False(IsTradable(universe, instruments, "EQ:AAPL.US", "2026-12-22T08:00:00Z"));
        Assert.True(IsTradable(universe, instruments, "FUT:ES.2027-03", "2026-12-22T08:00:00Z"));
        Assert.True(IsTradable(universe, instruments, "EQ:AAPL.US", "2026-12-24T17:59:00Z"));
        Assert.False(IsTradable(universe, instruments, "EQ:AAPL.US", "2026-12-24T18:00:00Z"));

        // And the future no longer trades after its last day, unlike the share
        Assert.True(IsTradable(universe, instruments, "FUT:ES.2027-03", "2027-03-19T14:00:00Z"));
        Assert.False(IsTradable(universe, instruments, "FUT:ES.2027-03", "2027-03-22T14:00:00Z"));
        Assert.True(IsTradable(universe, instruments, "EQ:AAPL.US", "2027-03-22T14:00:00Z"));
    }

    [Fact]
    public async Task User_changes_one_shipped_rule_and_adds_a_market()
    {
        // Given a user who sets the lot of Apple, and describes the shares of Paris
        using var host = BuildHost(
            ("MarketRules:apple:Symbols:0", "EQ:AAPL.US"),
            ("MarketRules:apple:Lot", "100"),
            ("MarketRules:paris:Symbols:0", "EQ:*.FR"),
            ("MarketRules:paris:Venue", "XPAR"),
            ("MarketRules:paris:Currency", "EUR"),
            ("MarketRules:paris:Ticks:0", "0.01"),
            ("MarketRules:paris:Lot", "1"),
            ("MarketRules:paris:Multiplier", "1"),
            ("MarketRules:paris:Calendar", "PARIS"),
            ("Calendars:PARIS:TimeZone", "Europe/Paris"),
            ("Calendars:PARIS:Sessions:0", "09:00-17:30"));

        // When Apple and LVMH are defined
        var instruments = await DefineAsync(host, "EQ:AAPL.US", "EQ:MC.FR");

        // Then both follow the rules of the user, and Apple keeps the rest of its market
        Assert.Equal(Quantity.FromDecimal(100m), instruments[0].Trading!.LotSize);
        Assert.Equal("USD", instruments[0].Currency.ToString());
        Assert.Equal("EUR", instruments[1].Currency.ToString());
    }

    [Theory]
    [InlineData("MES", "NQ", "MNQ", "RTY", "YM", "CL", "NG", "GC", "SI", "HG", "ZB", "ZN", "ZF", "6E", "ZC", "ZW", "ZS")]
    public async Task Every_future_shipped_can_be_defined(params string[] products)
    {
        using var host = BuildHost();

        var instruments = await DefineAsync(host, products.Select(product => $"FUT:{product}.2027-03").ToArray());

        Assert.Empty(TradableUniverse.Build(instruments, _today, _today).Rejections);
    }

    private static (decimal Tick, decimal Multiplier) RulesOf(List<Instrument> instruments, string symbol, decimal price)
    {
        var trading = instruments.Single(instrument => instrument.Name == symbol).Trading!;
        Assert.True(trading.TickTable.TryGetTick(Price.FromDecimal(price), out var tick));
        return (tick.Increment.ToDecimal(), trading.Multiplier);
    }

    private static bool IsTradable(TradableUniverse universe, List<Instrument> instruments, string symbol, string time)
    {
        Assert.True(universe.Specs.TryGetSlot(instruments.Single(instrument => instrument.Name == symbol).Id, out var slot));
        var instant = DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture).UtcDateTime;
        return universe.IsTradableAt(universe.Specs[slot], Timestamp.FromDateTime(instant));
    }

    /// <summary>Registers <paramref name="symbols"/>, each named after its symbol, and reads their definitions.</summary>
    private static async Task<List<Instrument>> DefineAsync(IHost host, params string[] symbols)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var massive = IdentifierScheme.ForSource(new DataSource("MASSIVE"));
        var descriptions = symbols.Select((symbol, index) =>
        {
            var parsed = NjordSymbol.Parse(symbol);
            DateOnly? end = parsed.Class == NjordSymbolClass.Future ? _lastTradingDay.AddDays(1) : null;
            return new InstrumentDescription(symbol, [
                DatedIdentifier.Since(parsed.ToIdentifier(), _listing),
                new DatedIdentifier(new InstrumentIdentifier(massive, $"CODE{index}"), _listing, end)]);
        });
        await host.Services.GetRequiredService<InstrumentReference>().MergeAsync(descriptions.ToList(), cancellation);

        var reader = host.Services.GetRequiredService<InstrumentDefinitionReader>();
        var instruments = new List<Instrument>();
        foreach (var symbol in symbols)
        {
            var definition = await reader.ReadAsync(NjordSymbol.Parse(symbol), _today, cancellation);
            Assert.Null(definition.Rejection);
            instruments.Add(definition.Instrument!);
        }

        return instruments;
    }

    private IHost BuildHost(params (string Key, string Value)[] rules)
    {
        var settings = rules.Select(rule => new KeyValuePair<string, string?>($"{HostComposition.ReferenceSection}:{rule.Key}", rule.Value));
        return HostComposition.CreateBuilder([], [new("Njord:Data:Folder", _folder), .. settings]).Build();
    }
}
