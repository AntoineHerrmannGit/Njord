using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class ContractCodeTests
{
    [Fact]
    public void Symbols_of_contracts_are_taken_apart()
    {
        Assert.Equal(new FutureCode("ES", 2027, 3), FutureCode.Of(NjordSymbol.Parse("FUT:ES.2027-03")));
        Assert.Equal(new OptionCode("AAPL.US", new DateOnly(2026, 12, 18), false, 252.5m), OptionCode.Of(NjordSymbol.Parse("OPT:AAPL.US.2026-12-18.P.252.5")));
    }

    [Fact]
    public void Symbol_of_another_class_has_no_contract_code()
    {
        var share = NjordSymbol.Parse("EQ:AAPL.US");

        Assert.Throws<ArgumentException>(() => FutureCode.Of(share));
        Assert.Throws<ArgumentException>(() => OptionCode.Of(share));
    }
}
