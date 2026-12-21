using Njord.Data.History;

namespace Njord.Data.Tests.History;

public sealed class InMemoryMarketDataStoreTests : MarketDataStoreContract
{
    protected override IMarketDataStore CreateStore()
        => new InMemoryMarketDataStore();
}
