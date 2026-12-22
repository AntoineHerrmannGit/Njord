using Njord.Composition;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference.CorporateActions;
using static Njord.Reference.Tests.ReferenceSamples;

namespace Njord.Reference.Tests.CorporateActions;

public sealed class CorporateActionUpdateTests : IDisposable
{
    private static readonly InstrumentId _apple = new(1842);
    private static readonly DateOnly _today = new(2026, 12, 21);
    private static readonly DateOnly _past = new(2020, 8, 31);
    private static readonly DateOnly _announced = new(2027, 2, 8);

    private readonly InstrumentEntry _entry = Entry(1842, "Apple Inc.", "EQ:AAPL.US", AtMassive("AAPL"));
    private readonly FakeCorporateActionProvider _provider = new();
    private readonly InMemoryCorporateActionStore _store = new();
    private readonly ReplayClock _clock = new(DayRange.StartOf(_today));
    private readonly CorporateActionUpdate _update;

    public CorporateActionUpdateTests()
    {
        _update = new CorporateActionUpdate(new KeyedServiceFactory<DataSource, ICorporateActionProvider>([_provider]), _store, _clock);
    }

    public void Dispose()
        => _update.Dispose();

    [Fact]
    public async Task Missing_actions_are_added_once()
    {
        _provider.Actions.AddRange([FourForOne(_past), Dividend(_announced, 0.26m)]);

        var first = await UpdateAsync();
        var second = await UpdateAsync();

        Assert.Equal((2, 0, 0), (first.AddedCount, first.CorrectedCount, first.WithdrawnCount));
        Assert.Equal((0, 0, 0), (second.AddedCount, second.CorrectedCount, second.WithdrawnCount));
        Assert.Equal(2, (await KnownAsync(_clock.Now)).Count);
    }

    [Fact]
    public async Task Correction_is_added_and_the_former_terms_stay_known_as_of_then()
    {
        _provider.Actions.Add(Dividend(_announced, 0.26m));
        await UpdateAsync();
        var before = _clock.Now;
        NextDay();
        _provider.Actions[0] = Dividend(_announced, 0.27m);

        var report = await UpdateAsync();

        Assert.Equal((0, 1, 0), (report.AddedCount, report.CorrectedCount, report.WithdrawnCount));
        Assert.Equal(0.26m, Assert.IsType<CashDividend>(Assert.Single(await KnownAsync(before))).AmountPerShare.Amount);
        Assert.Equal(0.27m, Assert.IsType<CashDividend>(Assert.Single(await KnownAsync(_clock.Now))).AmountPerShare.Amount);
    }

    [Fact]
    public async Task Announcement_cancelled_is_withdrawn_while_the_past_the_source_forgets_stays()
    {
        _provider.Actions.AddRange([FourForOne(_past), Dividend(_announced, 0.26m)]);
        await UpdateAsync();
        var before = _clock.Now;
        NextDay();
        _provider.Actions.Clear();

        var report = await UpdateAsync();

        Assert.Equal(1, report.WithdrawnCount);
        Assert.IsType<Split>(Assert.Single(await KnownAsync(_clock.Now)));
        Assert.Equal(2, (await KnownAsync(before)).Count);
    }

    [Fact]
    public async Task Actions_entered_by_hand_are_left_as_they_are()
    {
        var manual = new CorporateActionEntry(Dividend(_announced, 1m), CorporateActionEntry.Manual, null);
        await _store.SaveAsync(new CorporateActionBook(_apple, [manual], []), TestContext.Current.CancellationToken);
        await UpdateAsync();
        NextDay();

        var report = await UpdateAsync();

        Assert.Equal(0, report.WithdrawnCount);
        Assert.Single(await KnownAsync(_clock.Now));
    }

    [Fact]
    public async Task Source_is_asked_again_after_a_day_or_when_the_user_insists()
    {
        await UpdateAsync(onlyIfOutdated: true);
        var soon = await UpdateAsync(onlyIfOutdated: true);
        Assert.True(soon.WasUpToDate);
        Assert.Equal(1, _provider.Calls);

        await UpdateAsync();
        Assert.Equal(2, _provider.Calls);

        NextDay();
        await UpdateAsync(onlyIfOutdated: true);
        Assert.Equal(3, _provider.Calls);
    }

    [Fact]
    public async Task Failure_of_the_source_changes_nothing_and_is_asked_again()
    {
        _provider.Failure = new ReferenceFailure(ReferenceFailureReason.Unavailable, "Down.");

        var report = await UpdateAsync(onlyIfOutdated: true);
        await UpdateAsync(onlyIfOutdated: true);

        Assert.Equal("Down.", report.Failure);
        Assert.Equal(2, _provider.Calls);
        Assert.Null((await _store.LoadAsync(_apple, TestContext.Current.CancellationToken)).LastCheckOf(_provider.Source));
    }

    [Fact]
    public void Obstacles_are_told()
    {
        var index = Entry(1, "S&P 500", "IDX:SPX", AtMassive("I:SPX"));
        var uncoded = Entry(2, "Microsoft", "EQ:MSFT.US");

        Assert.Null(_update.FindObstacle(_entry, _provider.Source));
        Assert.Contains("neither a share nor a fund", _update.FindObstacle(index, _provider.Source), StringComparison.Ordinal);
        Assert.Contains("no code at MASSIVE", _update.FindObstacle(uncoded, _provider.Source), StringComparison.Ordinal);
        Assert.Contains("No provider", _update.FindObstacle(_entry, new DataSource("OTHER")), StringComparison.Ordinal);
    }

    private static Split FourForOne(DateOnly day)
        => new(_apple, day, Timestamp.UnixEpoch, new ShareRatio(4, 1));

    private static CashDividend Dividend(DateOnly day, decimal amount)
        => new(_apple, day, Timestamp.UnixEpoch, new Money(amount, new Currency("USD")), day.AddDays(3));

    private void NextDay()
        => _clock.TryAdvanceTo(_clock.Now + CorporateActionUpdate.MaximumAge);

    private Task<CorporateActionUpdateReport> UpdateAsync(bool onlyIfOutdated = false)
        => _update.UpdateAsync(_entry, _provider.Source, onlyIfOutdated, TestContext.Current.CancellationToken);

    private async Task<IReadOnlyList<CorporateAction>> KnownAsync(Timestamp time)
        => (await _store.LoadAsync(_apple, TestContext.Current.CancellationToken)).ActionsKnownAt(time);
}
