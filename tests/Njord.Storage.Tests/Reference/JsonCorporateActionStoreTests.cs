using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Reference.CorporateActions;
using Njord.Storage.Backends;
using Njord.Storage.Reference;

namespace Njord.Storage.Tests.Reference;

public sealed class JsonCorporateActionStoreTests : IDisposable
{
    private static readonly InstrumentId _apple = new(1842);
    private static readonly DateOnly _day = new(2020, 8, 31);
    private static readonly Timestamp _recorded = DayRange.StartOf(new DateOnly(2026, 12, 21));
    private static readonly DataSource _massive = new("MASSIVE");

    private readonly TemporaryFolder _folder = new();
    private readonly JsonCorporateActionStore _store;

    public JsonCorporateActionStoreTests()
    {
        _store = new JsonCorporateActionStore(new LocalDiskBackend(_folder.Path));
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    private string FilePath
        => Path.Combine(_folder.Path, "reference", "corporate-actions", "1842.json");

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public async Task Nothing_saved_loads_an_empty_book()
    {
        var book = await _store.LoadAsync(_apple, Cancellation);

        Assert.Empty(book.Entries);
        Assert.Null(book.LastCheckOf(_massive));
    }

    [Fact]
    public async Task Every_kind_of_action_loads_back_as_saved()
    {
        CorporateActionEntry[] entries =
        [
            new(new Split(_apple, _day, _recorded, new ShareRatio(4, 1)), _massive, null),
            new(new StockDividend(_apple, _day.AddDays(1), _recorded, new ShareRatio(1, 20)), _massive, null),
            new(new CashDividend(_apple, _day.AddDays(2), _recorded, new Money(0.205m, new Currency("USD")), _day.AddDays(9)), _massive, _recorded + CorporateActionUpdate.MaximumAge),
            new(new SpinOff(_apple, _day.AddDays(3), _recorded, new InstrumentId(7), new ShareRatio(1, 2)), CorporateActionEntry.Manual, null),
            new(new RightsIssue(_apple, _day.AddDays(4), _recorded, new InstrumentId(8), new ShareRatio(1, 5), Price.FromDecimal(12.5m)), CorporateActionEntry.Manual, null),
        ];

        await _store.SaveAsync(new CorporateActionBook(_apple, entries, [new CorporateActionCheck(_massive, _recorded)]), Cancellation);
        var loaded = await _store.LoadAsync(_apple, Cancellation);

        Assert.Equal(entries, loaded.Entries);
        Assert.Equal(_recorded, loaded.LastCheckOf(_massive));
    }

    [Fact]
    public async Task Action_written_by_hand_needs_only_its_terms()
    {
        await WriteAsync("""{ "actions": [ { "kind": "split", "exDate": "2020-08-31", "received": 4, "held": 1 } ] }""");

        var entry = Assert.Single((await _store.LoadAsync(_apple, Cancellation)).Entries);

        Assert.Equal(CorporateActionEntry.Manual, entry.Origin);
        Assert.Equal(new ShareRatio(4, 1), Assert.IsType<Split>(entry.Action).Ratio);
        Assert.True(entry.IsKnownAt(_recorded));
    }

    [Theory]
    [InlineData("""{ "actions": [ { "kind": "merger", "exDate": "2020-08-31" } ] }""", "merger")]
    [InlineData("""{ "actions": [ { "kind": "split", "exDate": "2020-08-31", "received": 4 } ] }""", "'held' is missing")]
    [InlineData("""{ "actions": [ """, "not a valid file")]
    public async Task Invalid_file_is_told_with_its_path_and_reason(string content, string reason)
    {
        await WriteAsync(content);

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => _store.LoadAsync(_apple, Cancellation));

        Assert.Contains("reference/corporate-actions/1842.json", exception.Message, StringComparison.Ordinal);
        Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
    }

    private async Task WriteAsync(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, content, Cancellation);
    }
}
