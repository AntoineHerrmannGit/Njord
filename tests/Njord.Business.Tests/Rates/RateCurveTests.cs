using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;
using Njord.Domain.Time;
using Njord.Host;

namespace Njord.Business.Tests.Rates;

/// <summary>
/// The rate curves pricing models are calibrated with (DATA-11): asked by currency and date whatever their source, kept
/// on disk with the revisions of the central banks, and never guessed.
/// </summary>
public sealed class RateCurveTests : IDisposable
{
    private static readonly Currency _euro = new("EUR");
    private static readonly RateCurveId _allGovernments = new(_euro, "ALL", new DataSource("ECB"));
    private static readonly DateOnly _friday = new(2026, 12, 18);
    private static readonly Timestamp _monday = DayRange.StartOf(new DateOnly(2026, 12, 21));
    private static readonly Timestamp _nextMonth = DayRange.StartOf(new DateOnly(2027, 1, 21));

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-rates-").FullName;

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Model_discounts_a_euro_bond_without_knowing_who_publishes_the_rates()
    {
        // Given a flat euro curve of 3 % recorded for Friday, and a two-year bond paying 3.0454534 % a year
        await RecordAsync(3, _monday);

        // When it is valued on Sunday with "the euro curve"
        var sunday = _friday.AddDays(2);
        var found = (await ReadAsync()).FindOn(sunday)!;
        var firstPayment = found.Curve.DiscountFactorAt(CurveTime.YearsBetween(sunday, sunday.AddYears(1)));
        var lastPayment = found.Curve.DiscountFactorAt(CurveTime.YearsBetween(sunday, sunday.AddYears(2)));

        // Then the curve is that of Friday, and the bond is worth its face value
        Assert.Equal(_friday, found.Day);
        Assert.Equal(100, (3.0454534 * firstPayment) + (103.0454534 * lastPayment), 1e-6);
    }

    [Fact]
    public async Task Backtest_run_again_after_a_revision_finds_the_rates_it_had()
    {
        // Given a curve recorded on Monday, that its source revised a month later
        await RecordAsync(3, _monday);
        await RecordAsync(3.2, _nextMonth);

        // When the curve is read as of Monday, and as known today
        var history = await ReadAsync();

        // Then each reading has its own rates
        Assert.Equal(0.03, history.FindOn(_friday, _monday)!.Curve.ZeroRateAt(10), 1e-12);
        Assert.Equal(0.032, history.FindOn(_friday)!.Curve.ZeroRateAt(10), 1e-12);
    }

    [Fact]
    public async Task Rates_nobody_published_are_never_guessed()
    {
        // Given a curve up to 30 years for one Friday
        await RecordAsync(3, _monday);
        var history = await ReadAsync();

        // When a day long after, or a maturity of 40 years, is asked for
        var longAfter = history.FindOn(_friday.AddMonths(2));
        var curve = history.FindOn(_friday)!.Curve;

        // Then there is no answer
        Assert.Null(longAfter);
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.ZeroRateAt(40));
    }

    private static PublishedRateCurve Flat(double percent)
        => new(_friday, new SvenssonCurve(new SvenssonParameters(percent, 0, 0, 0, 1, 1), 0.25, 30));

    /// <summary>Records the curve as a Host does, in its data folder.</summary>
    private async Task RecordAsync(double percent, Timestamp now)
    {
        using var host = CreateHost();
        var store = host.Services.GetRequiredService<IRateCurveStore>();
        var history = await store.LoadAsync(_allGovernments, Cancellation);
        await store.SaveAsync(history.With([Flat(percent)], now), Cancellation);
    }

    /// <summary>Reads the default euro curve from the disk, in another Host with the settings shipped.</summary>
    private async Task<RateCurveHistory> ReadAsync()
    {
        using var host = CreateHost();
        var history = await host.Services.GetRequiredService<RateCurveReader>().LoadDefaultAsync(_euro, Cancellation);
        return Assert.IsType<RateCurveHistory>(history);
    }

    private Microsoft.Extensions.Hosting.IHost CreateHost()
        => HostComposition.CreateBuilder([], [new KeyValuePair<string, string?>("Njord:Data:Folder", _folder)]).Build();
}
