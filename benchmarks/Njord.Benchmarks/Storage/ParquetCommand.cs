using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Benchmarks.Storage;

/// <summary>
/// The measure of the Parquet library (docs/05-format-market-data.md §6): for each library, compression and row
/// group size, writes and reads a realistic day of trades and of quotes, and reports times, file sizes, managed
/// allocations, and whether the data reads back exactly. <c>--quick</c> runs small days once, to check that the
/// measure still works; <c>--keep &lt;folder&gt;</c> also leaves sample files there, for the Python check.
/// </summary>
internal static class ParquetCommand
{
    public const string Name = "parquet";

    private static readonly IParquetCandidate[] _candidates = [new ParquetSharpCandidate()];
    private static readonly ParquetCompression[] _compressions = [ParquetCompression.None, ParquetCompression.Snappy, ParquetCompression.Zstd];

    public static async Task<int> RunAsync(string[] args)
    {
        var isQuick = args.Contains("--quick");
        var tradeCount = isQuick ? 20_000 : 1_000_000;
        var quoteCount = isQuick ? 60_000 : 3_000_000;
        int[] rowGroupSizes = isQuick ? [5_000, 50_000] : [128_000, 1_000_000];
        var runs = isQuick ? 1 : 3;
        var trades = MarketDayGenerator.Trades(tradeCount);
        var quotes = MarketDayGenerator.Quotes(quoteCount);
        var folder = Directory.CreateTempSubdirectory("njord-parquet-");
        var failures = 0;
        try
        {
            Console.WriteLine("| Library | Data | Compression, row group | File (MB) | Write (ms) | Read day (ms) | Read 1 hour (ms) | Allocated write (MB) | Allocated read (MB) | Reads back exactly |");
            Console.WriteLine("|---|---|---|---:|---:|---:|---:|---:|---:|---|");
            foreach (var candidate in _candidates)
            {
                foreach (var compression in _compressions)
                {
                    foreach (var rowGroupRows in rowGroupSizes)
                    {
                        var settings = new ParquetSettings(compression, rowGroupRows);
                        var tradeMeasure = await MeasureTradesAsync(candidate, trades, settings, folder.FullName, runs);
                        var quoteMeasure = await MeasureQuotesAsync(candidate, quotes, settings, folder.FullName, runs);
                        Report(tradeMeasure);
                        Report(quoteMeasure);
                        failures += CountUnexpectedLosses(candidate, tradeMeasure, quoteMeasure);
                    }
                }

                failures += await CheckMetadataAsync(candidate, folder.FullName);
            }

            Console.WriteLine("Medians over the runs. Allocations are managed allocations only: native memory of ParquetSharp is not counted.");
            var keepIndex = Array.IndexOf(args, "--keep");
            if (keepIndex >= 0 && keepIndex + 1 < args.Length)
            {
                await KeepSamplesAsync(args[keepIndex + 1], trades, quotes);
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        return failures == 0 ? 0 : 1;
    }

    #region Measures

    private static async Task<ParquetMeasure> MeasureTradesAsync(
        IParquetCandidate candidate, Trade[] trades, ParquetSettings settings, string folder, int runs)
    {
        var path = Path.Combine(folder, $"{candidate.Name}-trades.parquet");
        var metadata = Metadata("trades", trades.Length);
        var write = await TimeAsync(runs, () => candidate.WriteTradesAsync(path, trades, settings, metadata));
        Trade[] readBack = [];
        var read = await TimeAsync(runs, async () => readBack = await candidate.ReadTradesAsync(path));
        var hourStart = MarketDayGenerator.SessionOpen + TimeSpanNs.FromSeconds(3 * 3_600);
        var hourEnd = hourStart + TimeSpanNs.FromSeconds(3_600);
        Trade[] hour = [];
        var readHour = await TimeAsync(runs, async () => hour = await candidate.ReadTradesWithinAsync(path, hourStart, hourEnd));
        var expectedHour = trades.Count(trade => trade.ExchangeTime >= hourStart && trade.ExchangeTime < hourEnd);
        var isExact = readBack.AsSpan().SequenceEqual(trades) && hour.Length == expectedHour;
        return new ParquetMeasure(
            candidate.Name, $"{trades.Length:N0} trades", settings, new FileInfo(path).Length,
            write.Milliseconds, read.Milliseconds, readHour.Milliseconds, write.AllocatedBytes, read.AllocatedBytes, isExact);
    }

    private static async Task<ParquetMeasure> MeasureQuotesAsync(
        IParquetCandidate candidate, Quote[] quotes, ParquetSettings settings, string folder, int runs)
    {
        var path = Path.Combine(folder, $"{candidate.Name}-quotes.parquet");
        var metadata = Metadata("quotes", quotes.Length);
        var write = await TimeAsync(runs, () => candidate.WriteQuotesAsync(path, quotes, settings, metadata));
        Quote[] readBack = [];
        var read = await TimeAsync(runs, async () => readBack = await candidate.ReadQuotesAsync(path));
        var isExact = readBack.AsSpan().SequenceEqual(quotes);
        return new ParquetMeasure(
            candidate.Name, $"{quotes.Length:N0} quotes", settings, new FileInfo(path).Length,
            write.Milliseconds, read.Milliseconds, double.NaN, write.AllocatedBytes, read.AllocatedBytes, isExact);
    }

    private static async Task<(double Milliseconds, long AllocatedBytes)> TimeAsync(int runs, Func<Task> action)
    {
        await action();
        var milliseconds = new List<double>();
        var allocations = new List<long>();
        for (var run = 0; run < runs; run++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var watch = Stopwatch.StartNew();
            await action();
            watch.Stop();
            milliseconds.Add(watch.Elapsed.TotalMilliseconds);
            allocations.Add(GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore);
        }

        milliseconds.Sort();
        allocations.Sort();
        return (milliseconds[runs / 2], allocations[runs / 2]);
    }

    #endregion

    #region Checks and samples

    private static int CountUnexpectedLosses(IParquetCandidate candidate, ParquetMeasure trades, ParquetMeasure quotes)
    {
        if (trades.IsExact && quotes.IsExact)
        {
            return 0;
        }

        Console.WriteLine($"FAILED: {candidate.Name} did not read back exactly what it wrote ({trades.Settings}).");
        return 1;
    }

    private static async Task<int> CheckMetadataAsync(IParquetCandidate candidate, string folder)
    {
        var metadata = await candidate.ReadMetadataAsync(Path.Combine(folder, $"{candidate.Name}-trades.parquet"));
        if (metadata.TryGetValue("njord.schema_version", out var version) && version == "1")
        {
            return 0;
        }

        Console.WriteLine($"FAILED: {candidate.Name} lost the metadata of the file.");
        return 1;
    }

    private static Dictionary<string, string> Metadata(string dataType, int count)
        => new()
        {
            ["njord.schema_version"] = "1",
            ["njord.series"] = $"{MarketDayGenerator.Instrument}/{dataType}/POLYGON",
            ["njord.instrument_id"] = MarketDayGenerator.Instrument.Value.ToString(CultureInfo.InvariantCulture),
            ["njord.data_type"] = dataType,
            ["njord.source"] = "POLYGON",
            ["njord.day"] = MarketDayGenerator.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["njord.complete"] = "true",
            ["njord.provenance.dataset"] = $"stocks/{dataType}",
            ["njord.provenance.retrieved_at"] = (DayRange.StartOf(MarketDayGenerator.Day.AddDays(1)) + TimeSpanNs.FromSeconds(3_600)).ToString(),
            ["njord.provenance.connector_version"] = "1.0.0",
            ["njord.benchmark.rows"] = count.ToString(CultureInfo.InvariantCulture),
        };

    private static async Task KeepSamplesAsync(string folder, Trade[] trades, Quote[] quotes)
    {
        Directory.CreateDirectory(folder);
        var settings = new ParquetSettings(ParquetCompression.Zstd, 128_000);
        var sampleTrades = trades[..Math.Min(1_000, trades.Length)];
        var sampleQuotes = quotes[..Math.Min(1_000, quotes.Length)];
        foreach (var candidate in _candidates)
        {
            var prefix = candidate.Name.Replace(".", string.Empty, StringComparison.Ordinal);
            await candidate.WriteTradesAsync(Path.Combine(folder, $"{prefix}-trades.parquet"), sampleTrades, settings, Metadata("trades", sampleTrades.Length));
            await candidate.WriteQuotesAsync(Path.Combine(folder, $"{prefix}-quotes.parquet"), sampleQuotes, settings, Metadata("quotes", sampleQuotes.Length));
        }

        var expected = new Dictionary<string, object>
        {
            ["trades"] = sampleTrades.Take(3).Select(trade => new[]
            {
                trade.ExchangeTime.Nanoseconds.ToString(CultureInfo.InvariantCulture),
                trade.Price.ToDecimal().ToString(CultureInfo.InvariantCulture),
                trade.Size.ToDecimal().ToString(CultureInfo.InvariantCulture),
            }),
            ["first_empty_ask_row"] = Array.FindIndex(sampleQuotes, quote => !quote.Ask.IsDefined),
        };
        await File.WriteAllTextAsync(Path.Combine(folder, "expected.json"), JsonSerializer.Serialize(expected));
        Console.WriteLine($"Samples kept in {folder}.");
    }

    private static void Report(ParquetMeasure measure)
    {
        var readHour = double.IsNaN(measure.ReadHourMilliseconds)
            ? "-"
            : measure.ReadHourMilliseconds.ToString("N1", CultureInfo.InvariantCulture);
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"| {measure.Library} | {measure.Data} | {measure.Settings} | {measure.FileBytes / 1_048_576.0:N1} | {measure.WriteMilliseconds:N1} | {measure.ReadMilliseconds:N1} | {readHour} | {measure.WriteAllocatedBytes / 1_048_576.0:N1} | {measure.ReadAllocatedBytes / 1_048_576.0:N1} | {(measure.IsExact ? "yes" : "no")} |"));
    }

    #endregion
}
