using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;

namespace Njord.Host.Tests;

public sealed class HistoryLoadPlannerTests : IDisposable
{
    private static readonly InstrumentId _meta = new(7);
    private static readonly DateOnly _listing = new(2012, 5, 18);
    private static readonly DateOnly _renaming = new(2022, 6, 9);
    private static readonly DateOnly _today = new(2026, 12, 22);
    private static readonly DataSource _massive = new("MASSIVE");

    private readonly InstrumentReference _reference;
    private readonly HistoryLoadPlanner _planner;

    public HistoryLoadPlannerTests()
    {
        var before = new ValidityPeriod(DayRange.StartOf(_listing), DayRange.StartOf(_renaming));
        var after = ValidityPeriod.Since(DayRange.StartOf(_renaming));
        var entry = new InstrumentEntry(_meta, "Meta Platforms", [
            new IdentifierMapping(_meta, NjordSymbol.Parse("EQ:FB.US").ToIdentifier(), before),
            new IdentifierMapping(_meta, NjordSymbol.Parse("EQ:META.US").ToIdentifier(), after)]);
        _reference = new InstrumentReference(new InMemoryReferenceDataStore([entry]));
        _planner = new HistoryLoadPlanner(_reference, new ReplayClock(DayRange.StartOf(_today)));
    }

    public void Dispose()
        => _reference.Dispose();

    [Fact]
    public async Task Symbol_of_today_gives_the_instrument_with_its_former_symbols()
    {
        var (load, rejection) = await PlanAsync("EQ:META.US", null, new DateOnly(2020, 1, 1), _today);

        Assert.Null(rejection);
        Assert.Equal(_meta, load!.Series.Instrument);
        Assert.Equal(new DayRange(new DateOnly(2020, 1, 1), _today), load.Days);
        Assert.Equal(["EQ:FB.US", "EQ:META.US"], load.Symbols.Select(period => period.Symbol.Text));
    }

    [Fact]
    public async Task Former_symbol_needs_a_day_it_was_used()
    {
        var (today, rejection) = await PlanAsync("EQ:FB.US", null, new DateOnly(2020, 1, 1), _today);
        var (then, _) = await PlanAsync("EQ:FB.US", new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1), _today);

        Assert.Null(today);
        Assert.Contains("EQ:FB.US", rejection, StringComparison.Ordinal);
        Assert.Equal(_meta, then!.Series.Instrument);
    }

    [Fact]
    public async Task Days_the_instrument_did_not_exist_are_refused_or_left_out()
    {
        var (none, rejection) = await PlanAsync("EQ:META.US", null, new DateOnly(2010, 1, 1), new DateOnly(2011, 1, 1));
        var (some, _) = await PlanAsync("EQ:META.US", null, new DateOnly(2010, 1, 1), new DateOnly(2013, 1, 1));

        Assert.Null(none);
        Assert.Contains("did not exist", rejection, StringComparison.Ordinal);
        Assert.Equal(_listing, some!.Days.First);
    }

    private Task<(HistoryLoad? Load, string? Rejection)> PlanAsync(string symbol, DateOnly? symbolDay, DateOnly first, DateOnly last)
    {
        var command = new HistoryLoadCommand(Guid.NewGuid(), NjordSymbol.Parse(symbol), symbolDay, MarketDataType.Trades, _massive, new DayRange(first, last));
        return _planner.PlanAsync(command, TestContext.Current.CancellationToken);
    }
}
