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

    /// <summary>Apple as <paramref name="id"/>, known at Massive as <paramref name="massiveCode"/>.</summary>
    public static InstrumentEntry Apple(InstrumentId id, string massiveCode)
    {
        var since = ValidityPeriod.Since(DayRange.StartOf(new DateOnly(1980, 12, 12)));
        var massive = new InstrumentIdentifier(IdentifierScheme.ForSource(new DataSource("MASSIVE")), massiveCode);
        return new InstrumentEntry(id, "Apple Inc.", [
            new IdentifierMapping(id, NjordSymbol.Parse("EQ:AAPL.US").ToIdentifier(), since),
            new IdentifierMapping(id, massive, since)]);
    }

    /// <summary>Writes <see cref="AppleFile"/> in the data folder <paramref name="dataFolder"/>.</summary>
    public static async Task WriteAppleAsync(string dataFolder, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(dataFolder, "reference");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "equity.json"), AppleFile, cancellationToken);
    }
}
