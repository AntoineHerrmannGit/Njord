using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Connector.Massive.Tests.Fakes;

/// <summary>Tickers of shares, unless told otherwise, that can change from a given day, as the instrument reference will give them.</summary>
internal sealed class DatedCodes : IProviderCodes
{
    private readonly List<(InstrumentId Instrument, DateOnly From, ProviderCode Code)> _codes = [];

    public void Set(InstrumentId instrument, string code, NjordSymbolClass instrumentClass = NjordSymbolClass.Equity)
        => _codes.Add((instrument, DateOnly.MinValue, new ProviderCode(code, instrumentClass)));

    public void SetFrom(InstrumentId instrument, DateOnly from, string code)
        => _codes.Add((instrument, from, new ProviderCode(code, NjordSymbolClass.Equity)));

    public Task<ProviderCode?> FindCodeAsync(InstrumentId instrument, DataSource source, DateOnly day, CancellationToken cancellationToken)
        => Task.FromResult(_codes.Where(code => code.Instrument == instrument && code.From <= day).OrderBy(code => code.From).Select(code => code.Code).LastOrDefault());
}
