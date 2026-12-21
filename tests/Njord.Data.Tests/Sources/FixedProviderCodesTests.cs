using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Data.Tests.Sources;

public sealed class FixedProviderCodesTests
{
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly DataSource _other = new("OTHER");
    private static readonly InstrumentId _apple = new(1842);
    private static readonly DateOnly _monday = new(2026, 12, 14);

    [Fact]
    public void Code_is_the_one_of_the_source_on_every_day()
    {
        var codes = new FixedProviderCodes([new ProviderCode(_massive, _apple, "AAPL"), new ProviderCode(_other, _apple, "AAPL.O")]);

        Assert.Equal("AAPL", codes.FindCode(_apple, _massive, _monday));
        Assert.Equal("AAPL", codes.FindCode(_apple, _massive, _monday.AddYears(-10)));
        Assert.Equal("AAPL.O", codes.FindCode(_apple, _other, _monday));
        Assert.Null(codes.FindCode(new InstrumentId(7), _massive, _monday));
    }

    [Fact]
    public void Two_codes_for_an_instrument_at_a_source_are_refused()
    {
        Assert.Throws<ArgumentException>(
            () => new FixedProviderCodes([new ProviderCode(_massive, _apple, "AAPL"), new ProviderCode(_massive, _apple, "APPL")]));
    }

    [Fact]
    public void Blank_code_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new FixedProviderCodes([new ProviderCode(_massive, _apple, " ")]));
    }
}
