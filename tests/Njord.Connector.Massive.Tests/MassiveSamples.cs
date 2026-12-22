using Njord.Connector.Massive.Tests.Fakes;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Tests;

/// <summary>A connector over a fake server, and the dates and series of the tests.</summary>
internal sealed class MassiveSamples : IDisposable
{
    public const string ApiKey = "test-key-123";

    public static readonly DataSource MassiveSource = new("MASSIVE");
    public static readonly InstrumentId Apple = new(1842);
    public static readonly DateOnly Monday = new(2026, 12, 14);
    public static readonly SeriesKey AppleTrades = new(Apple, MarketDataType.Trades, MassiveSource);
    public static readonly SeriesKey AppleQuotes = new(Apple, MarketDataType.Quotes, MassiveSource);
    public static readonly SeriesKey AppleMinuteBars = new(Apple, MarketDataType.Bars(BarPeriod.OneMinute), MassiveSource);

    private readonly HttpClient _http;

    public MassiveSamples()
    {
        Secrets.Set("massive.api_key", ApiKey);
        _http = new HttpClient(Server);
        Codes = new DatedCodes();
        Codes.Set(Apple, "AAPL");
        var options = MassiveOptions.FreePlan with
        {
            CallsPerMinute = null,
            IndexOptionRoots = new Dictionary<string, string> { ["SPXW"] = "SPX" },
        };
        Connection = new MassiveConnection(_http, options, Secrets, Clock);
        Provider = new MassiveHistoricalDataProvider(Connection, Codes);
    }

    public FakeMassiveServer Server { get; } = new();

    public DictionarySecretProvider Secrets { get; } = new();

    public DatedCodes Codes { get; }

    public ReplayClock Clock { get; } = new(StartOf(Monday.AddDays(4)) + TimeSpanNs.FromSeconds(18 * 3_600));

    public MassiveConnection Connection { get; }

    public MassiveHistoricalDataProvider Provider { get; }

    public static Timestamp StartOf(DateOnly day)
        => DayRange.StartOf(day);

    public static Timestamp At(DateOnly day, int hour, int minute)
        => StartOf(day) + TimeSpanNs.FromSeconds((hour * 3_600) + (minute * 60));

    public void Dispose()
        => _http.Dispose();
}
