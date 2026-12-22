using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;

namespace Njord.Business.Tests.MarketData;

/// <summary>Apple in the instrument reference of the desk, known at Massive under the ticker <c>AAPL</c>.</summary>
internal static class ReferenceSamples
{
    /// <summary>The file <c>reference/equity.json</c> of a data folder holding Apple as instrument 1842.</summary>
    public const string AppleFile = """
        {
          "instruments": [
            {
              "id": 1842,
              "name": "Apple Inc.",
              "identifiers": [
                { "scheme": "NJORD", "value": "EQ:AAPL.US", "from": "1980-12-12" },
                { "scheme": "MASSIVE", "value": "AAPL", "from": "1980-12-12" }
              ]
            }
          ]
        }
        """;

    /// <summary>The file <c>reference/equity.json</c> of a data folder holding Meta as instrument 7, <c>FB</c> until it was renamed on June 9th, 2022.</summary>
    public const string MetaFile = """
        {
          "instruments": [
            {
              "id": 7,
              "name": "Meta Platforms, Inc.",
              "identifiers": [
                { "scheme": "NJORD", "value": "EQ:FB.US", "from": "2012-05-18", "until": "2022-06-09" },
                { "scheme": "NJORD", "value": "EQ:META.US", "from": "2022-06-09" },
                { "scheme": "MASSIVE", "value": "FB", "from": "2012-05-18", "until": "2022-06-09" },
                { "scheme": "MASSIVE", "value": "META", "from": "2022-06-09" }
              ]
            }
          ]
        }
        """;

    /// <summary>Apple as <paramref name="id"/>, known at Massive as <paramref name="massiveCode"/>.</summary>
    public static InstrumentEntry Apple(InstrumentId id, string massiveCode)
    {
        var since = ValidityPeriod.Since(DayRange.StartOf(new DateOnly(1980, 12, 12)));
        var massive = new InstrumentIdentifier(IdentifierScheme.ForSource(new DataSource("MASSIVE")), massiveCode);
        return new InstrumentEntry(id, "Apple Inc.", [
            new IdentifierMapping(id, NjordSymbol.Parse("EQ:AAPL.US").ToIdentifier(), since),
            new IdentifierMapping(id, massive, since)]);
    }

    /// <summary>The gold future of April 2025 as <paramref name="id"/>, known at Massive as <c>GCJ5</c>.</summary>
    public static InstrumentEntry GoldApril2025(InstrumentId id)
    {
        var since = ValidityPeriod.Since(DayRange.StartOf(new DateOnly(2023, 5, 30)));
        var massive = new InstrumentIdentifier(IdentifierScheme.ForSource(new DataSource("MASSIVE")), "GCJ5");
        return new InstrumentEntry(id, "GCJ5 Future", [
            new IdentifierMapping(id, NjordSymbol.Parse("FUT:GC.2025-04").ToIdentifier(), since),
            new IdentifierMapping(id, massive, since)]);
    }

    /// <summary>Writes <see cref="AppleFile"/> in the data folder <paramref name="dataFolder"/>.</summary>
    public static Task WriteAppleAsync(string dataFolder, CancellationToken cancellationToken)
        => WriteEquitiesAsync(dataFolder, AppleFile, cancellationToken);

    /// <summary>Writes <paramref name="file"/> as the equities of the data folder <paramref name="dataFolder"/>.</summary>
    public static async Task WriteEquitiesAsync(string dataFolder, string file, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(dataFolder, "reference");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "equity.json"), file, cancellationToken);
    }
}
