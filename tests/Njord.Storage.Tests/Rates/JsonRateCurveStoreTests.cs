using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;
using Njord.Domain.Time;
using Njord.Storage.Backends;
using Njord.Storage.Rates;

namespace Njord.Storage.Tests.Rates;

public sealed class JsonRateCurveStoreTests : IDisposable
{
    private static readonly RateCurveId _id = new(new Currency("EUR"), "ALL", new DataSource("ECB"));
    private static readonly DateOnly _day = new(2026, 12, 21);
    private static readonly Timestamp _recorded = DayRange.StartOf(new DateOnly(2026, 12, 22));

    private readonly TemporaryFolder _folder = new();
    private readonly JsonRateCurveStore _store;

    public JsonRateCurveStoreTests()
    {
        _store = new JsonRateCurveStore(new LocalDiskBackend(_folder.Path));
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    private string FilePath
        => Path.Combine(_folder.Path, "rates", "EUR.ALL.ECB.json");

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public async Task Nothing_saved_loads_an_empty_history()
    {
        var history = await _store.LoadAsync(_id, Cancellation);

        Assert.Empty(history.Versions);
        Assert.Null(history.LastCheck);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public async Task Both_forms_of_curve_load_back_with_their_exact_figures()
    {
        var svensson = new SvenssonCurve(
            new SvenssonParameters(1.6511221265, 1.0182126095, 1.7941013869, 6.3777192123, 0.9671439416, 15.917105409), 0.25, 30);
        var parYields = new ParYieldCurve([new ParYield(1 / 12.0, 4.31), new ParYield(1, 4.76)]);
        var saved = RateCurveHistory.Empty(_id).With([new(_day, svensson), new(_day.AddDays(-1), parYields)], _recorded);

        await _store.SaveAsync(saved, Cancellation);
        var loaded = await _store.LoadAsync(_id, Cancellation);

        Assert.Equal(_recorded, loaded.LastCheck);
        Assert.Equal(2, loaded.Versions.Count);
        Assert.True(loaded.FindOn(_day)!.Curve.HasSameFiguresAs(svensson));
        Assert.True(loaded.FindOn(_day.AddDays(-1))!.Curve.HasSameFiguresAs(parYields));
        Assert.All(loaded.Versions, version => Assert.Equal(_recorded, version.KnownSince));
    }

    [Theory]
    [InlineData("""{ "curves": [ """, "not a valid file")]
    [InlineData("""{ "curves": [ { "day": "2026-12-21", "knownSince": "2026-12-22T00:00:00Z" } ] }""", "either 'svensson' or 'parYields'")]
    [InlineData("""{ "curves": [ { "day": "2026-12-21", "knownSince": "2026-12-22T00:00:00Z", "svensson": { "beta0": 3 } } ] }""", "2026-12-21")]
    public async Task Invalid_file_is_told_with_its_path_and_reason(string content, string reason)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, content, Cancellation);

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => _store.LoadAsync(_id, Cancellation));

        Assert.Contains("rates/EUR.ALL.ECB.json", exception.Message, StringComparison.Ordinal);
        Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
    }
}
