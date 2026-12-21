using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;
using Njord.Storage.Backends;
using Njord.Storage.Reference;

namespace Njord.Storage.Tests.Reference;

public sealed class JsonReferenceDataStoreTests : IDisposable
{
    private static readonly DateOnly _listing = new(2012, 5, 18);
    private static readonly DateOnly _renaming = new(2022, 6, 9);
    private static readonly IdentifierScheme _massive = IdentifierScheme.ForSource(new DataSource("MASSIVE"));

    private readonly TemporaryFolder _folder = new();
    private readonly JsonReferenceDataStore _store;

    public JsonReferenceDataStoreTests()
    {
        _store = new JsonReferenceDataStore(new LocalDiskBackend(_folder.Path));
    }

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public async Task Nothing_saved_loads_nothing()
    {
        Assert.Empty(await _store.LoadAsync(Cancellation));
    }

    [Fact]
    public async Task Saved_instruments_load_back_with_their_dated_identifiers()
    {
        var meta = Meta();
        var index = Index();

        await _store.SaveAsync([meta, index], Cancellation);
        var loaded = await _store.LoadAsync(Cancellation);

        Assert.Equal(2, loaded.Count);
        var loadedMeta = loaded.Single(entry => entry.Id == meta.Id);
        Assert.Equal("Meta Platforms", loadedMeta.Name);
        Assert.Equal(meta.Identifiers.ToHashSet(), loadedMeta.Identifiers.ToHashSet());
        Assert.Equal("EQ:FB.US", loadedMeta.SymbolOn(_renaming.AddDays(-1))!.Text);
    }

    [Fact]
    public async Task Each_class_of_symbol_has_its_own_readable_file()
    {
        await _store.SaveAsync([Meta(), Index()], Cancellation);

        var folder = Path.Combine(_folder.Path, "reference");
        Assert.Equal(["equity.json", "index.json"], Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        var equity = await File.ReadAllTextAsync(Path.Combine(folder, "equity.json"), Cancellation);
        Assert.Contains("\"scheme\": \"NJORD\"", equity, StringComparison.Ordinal);
        Assert.Contains("\"value\": \"EQ:META.US\"", equity, StringComparison.Ordinal);
        Assert.Contains("\"from\": \"2022-06-09\"", equity, StringComparison.Ordinal);
        Assert.Contains("\"until\": \"2022-06-09\"", equity, StringComparison.Ordinal);
        Assert.DoesNotContain("venue", equity, StringComparison.Ordinal);
    }

    [Fact]
    public async Task File_left_empty_is_deleted()
    {
        await _store.SaveAsync([Meta(), Index()], Cancellation);

        await _store.SaveAsync([Index()], Cancellation);

        Assert.Equal(["index.json"], Directory.GetFiles(Path.Combine(_folder.Path, "reference")).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Venue_of_a_ticker_is_kept()
    {
        var id = new InstrumentId(3);
        var since = ValidityPeriod.Since(DayRange.StartOf(_listing));
        var apple = new InstrumentEntry(id, "Apple Inc.", [
            new IdentifierMapping(id, NjordSymbol.Parse("EQ:AAPL.US").ToIdentifier(), since),
            new IdentifierMapping(id, new InstrumentIdentifier(IdentifierScheme.Ticker, "AAPL", new Venue("XNAS")), since)]);

        await _store.SaveAsync([apple], Cancellation);
        var loaded = await _store.LoadAsync(Cancellation);

        Assert.Equal(apple.Identifiers.ToHashSet(), loaded[0].Identifiers.ToHashSet());
    }

    [Fact]
    public async Task Instrument_written_by_hand_is_read()
    {
        await WriteAsync("index.json", """
            {
              "instruments": [
                {
                  "id": 12,
                  "name": "S&P 500",
                  "identifiers": [
                    { "scheme": "NJORD", "value": "IDX:SPX", "from": "1957-03-04" },
                    { "scheme": "MASSIVE", "value": "I:SPX", "from": "1957-03-04" }
                  ]
                }
              ]
            }
            """);

        var loaded = await _store.LoadAsync(Cancellation);

        Assert.Equal(new InstrumentId(12), loaded[0].Id);
        Assert.Equal("I:SPX", loaded[0].ValueOn(_massive, new DateOnly(2026, 12, 21)));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "instruments": [ { "id": 1, "name": "S&P 500", "identifiers": [ { "scheme": "NJORD", "value": "SPX", "from": "1957-03-04" } ] } ] }""")]
    [InlineData("""{ "instruments": [ { "id": 1, "name": "S&P 500", "identifiers": [ { "scheme": "NJORD", "value": "IDX:SPX", "from": "04/03/1957" } ] } ] }""")]
    [InlineData("""{ "instruments": [ { "id": 0, "name": "S&P 500", "identifiers": [ { "scheme": "NJORD", "value": "IDX:SPX", "from": "1957-03-04" } ] } ] }""")]
    [InlineData("""{ "instruments": [ { "id": 1, "name": "S&P 500" } ] }""")]
    public async Task Invalid_file_is_reported_with_its_name(string content)
    {
        await WriteAsync("index.json", content);

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() => _store.LoadAsync(Cancellation));

        Assert.Contains("reference/index.json", exception.Message, StringComparison.Ordinal);
    }

    private async Task WriteAsync(string name, string content)
    {
        var folder = Path.Combine(_folder.Path, "reference");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, name), content, Cancellation);
    }

    private static InstrumentEntry Meta()
    {
        var id = new InstrumentId(7);
        var before = new ValidityPeriod(DayRange.StartOf(_listing), DayRange.StartOf(_renaming));
        var after = ValidityPeriod.Since(DayRange.StartOf(_renaming));
        return new InstrumentEntry(id, "Meta Platforms", [
            new IdentifierMapping(id, NjordSymbol.Parse("EQ:FB.US").ToIdentifier(), before),
            new IdentifierMapping(id, NjordSymbol.Parse("EQ:META.US").ToIdentifier(), after),
            new IdentifierMapping(id, new InstrumentIdentifier(_massive, "META"), after)]);
    }

    private static InstrumentEntry Index()
    {
        var id = new InstrumentId(8);
        var since = ValidityPeriod.Since(DayRange.StartOf(new DateOnly(1957, 3, 4)));
        return new InstrumentEntry(id, "S&P 500", [new IdentifierMapping(id, NjordSymbol.Parse("IDX:SPX").ToIdentifier(), since)]);
    }
}
