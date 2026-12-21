using Njord.Domain.Time;

namespace Njord.Domain.MarketData;

/// <summary>
/// Where a day of history comes from, kept with it: the source, the dataset of the source, when it was retrieved, and
/// which version of the connector retrieved it. It tells, long after, how a stored value was obtained.
/// </summary>
public sealed record DataProvenance
{
    /// <summary>Creates a provenance.</summary>
    /// <exception cref="ArgumentException"><paramref name="dataset"/> or <paramref name="connectorVersion"/> is blank.</exception>
    public DataProvenance(DataSource source, string dataset, Timestamp retrievedAt, string connectorVersion)
    {
        if (string.IsNullOrWhiteSpace(dataset))
        {
            throw new ArgumentException("A provenance names the dataset of its source.", nameof(dataset));
        }

        if (string.IsNullOrWhiteSpace(connectorVersion))
        {
            throw new ArgumentException("A provenance names the version of the connector.", nameof(connectorVersion));
        }

        Source = source;
        Dataset = dataset;
        RetrievedAt = retrievedAt;
        ConnectorVersion = connectorVersion;
    }

    /// <summary>The source, e.g. <c>POLYGON</c>.</summary>
    public DataSource Source { get; }

    /// <summary>The dataset or endpoint of the source, e.g. <c>stocks/trades</c>.</summary>
    public string Dataset { get; }

    /// <summary>When the data was retrieved from the source.</summary>
    public Timestamp RetrievedAt { get; }

    /// <summary>Version of the connector that retrieved it, e.g. <c>1.0.0</c>.</summary>
    public string ConnectorVersion { get; }
}
