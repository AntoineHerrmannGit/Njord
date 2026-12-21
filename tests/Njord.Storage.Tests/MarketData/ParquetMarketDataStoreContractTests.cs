using Njord.Data.History;
using Njord.Data.Tests.History;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Storage.Tests.MarketData;

public sealed class ParquetMarketDataStoreContractTests : MarketDataStoreContract, IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose()
        => _folder.Dispose();

    protected override IMarketDataStore CreateStore()
        => new ParquetMarketDataStore(new LocalDiskBackend(_folder.Path));
}
