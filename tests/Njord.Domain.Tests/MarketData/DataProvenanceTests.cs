using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.MarketData;

public sealed class DataProvenanceTests
{
    private static readonly DataSource _polygon = new("POLYGON");

    [Fact]
    public void Provenance_keeps_how_the_data_was_obtained()
    {
        var retrievedAt = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 18, 0, 0, DateTimeKind.Utc));

        var provenance = new DataProvenance(_polygon, "stocks/trades", retrievedAt, "1.0.0");

        Assert.Equal(_polygon, provenance.Source);
        Assert.Equal("stocks/trades", provenance.Dataset);
        Assert.Equal(retrievedAt, provenance.RetrievedAt);
        Assert.Equal("1.0.0", provenance.ConnectorVersion);
    }

    [Theory]
    [InlineData("", "1.0.0")]
    [InlineData("stocks/trades", " ")]
    public void Provenance_without_dataset_or_connector_version_is_rejected(string dataset, string connectorVersion)
    {
        Assert.Throws<ArgumentException>(() => new DataProvenance(_polygon, dataset, Timestamp.UnixEpoch, connectorVersion));
    }
}
