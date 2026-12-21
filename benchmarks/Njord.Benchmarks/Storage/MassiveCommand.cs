using System.Diagnostics;
using System.Globalization;
using Njord.Composition;
using Njord.Connector.Massive;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Platform.Secrets;
using Njord.Platform.Time;
using Njord.Reference;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Benchmarks.Storage;

/// <summary>
/// Loads real minute bars of Massive into a Parquet store and reports what it cost and weighs, to check the connector
/// and the files on real data (docs/05-format-market-data.md §6, §7). Calls the paid API: never run in CI.
/// <c>massive --ticker AAPL --from 2026-12-07 --to 2026-12-11 --secrets &lt;file&gt; --store &lt;folder&gt;</c>;
/// then <c>python check_store.py &lt;folder&gt;</c>.
/// </summary>
internal static class MassiveCommand
{
    public const string Name = "massive";

    public static async Task<int> RunAsync(string[] args)
    {
        var ticker = Argument(args, "--ticker");
        var fromText = Argument(args, "--from");
        var toText = Argument(args, "--to");
        var secretsPath = Argument(args, "--secrets");
        var storeFolder = Argument(args, "--store");
        if (ticker is null || fromText is null || toText is null || secretsPath is null || storeFolder is null)
        {
            Console.Error.WriteLine("Usage: massive --ticker AAPL --from 2026-12-07 --to 2026-12-11 --secrets <file> --store <folder>");
            return 2;
        }

        var days = new DayRange(
            DateOnly.ParseExact(fromText, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateOnly.ParseExact(toText, "yyyy-MM-dd", CultureInfo.InvariantCulture));
        var options = MassiveOptions.FreePlan;
        var clock = new SystemClock();
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore());
        var registration = await reference.RegisterAsync(
            ticker, NjordSymbol.Parse($"EQ:{ticker}.US"), days.First, [new InstrumentIdentifier(IdentifierScheme.ForSource(options.Source), ticker)], CancellationToken.None);
        var series = new SeriesKey(registration.Instrument, MarketDataType.Bars(BarPeriod.OneMinute), options.Source);
        var codes = new ReferenceProviderCodes(reference);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var massive = new MassiveHistoricalDataProvider(new MassiveConnection(http, options, new FileSecretProvider(secretsPath), clock), codes);
        var history = new HistoricalDataService(
            new ParquetMarketDataStore(new LocalDiskBackend(storeFolder)), new KeyedServiceFactory<DataSource, IHistoricalDataProvider>([massive]), new NoMarketDataCache(), clock);

        var watch = Stopwatch.StartNew();
        var result = await history.GetAsync<Bar>(series, DayRange.StartOf(days.First), DayRange.StartOf(days.Last.AddDays(1)), CancellationToken.None);
        if (!result.IsSuccess)
        {
            Console.Error.WriteLine($"Failed: {result.Failure!.Reason}, {result.Failure.ProviderFailure?.Reason}: {result.Failure.ProviderFailure?.Message}");
            return 1;
        }

        Console.WriteLine($"| Day | Bars | First bar (UTC) | Last bar (UTC) |");
        Console.WriteLine("|---|---:|---|---|");
        await foreach (var day in result.Days)
        {
            var bars = day.Events.Span;
            var first = bars.IsEmpty ? "-" : bars[0].Start.ToString();
            var last = bars.IsEmpty ? "-" : bars[^1].Start.ToString();
            Console.WriteLine($"| {day.Day:yyyy-MM-dd} | {bars.Length} | {first} | {last} |");
        }

        var files = Directory.GetFiles(Path.Combine(storeFolder, "marketdata"), "*.parquet", SearchOption.AllDirectories);
        var totalBytes = files.Sum(file => new FileInfo(file).Length);
        Console.WriteLine($"{files.Length} files, {totalBytes / 1024.0:F1} KB, loaded in {watch.ElapsedMilliseconds} ms.");
        return 0;
    }

    private static string? Argument(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        if (index < 0 || index + 1 >= args.Length)
        {
            return null;
        }

        return args[index + 1];
    }
}
