using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Conventions;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments.Conventions;

public sealed class RateIndexTests
{
    [Fact]
    public void Index_exposes_its_conventions()
    {
        Assert.Equal("EURIBOR-6M", Euribor6M.ToString());
        Assert.Equal(new Tenor(6, TenorUnit.Month), Euribor6M.Tenor);
        Assert.Equal(Eur, Euribor6M.Currency);
    }

    [Fact]
    public void Invalid_index_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new RateIndex("", Eur, Tenor.Overnight, DayCountConvention.Act360));
        Assert.Throws<ArgumentException>(() => new RateIndex("ESTR", Currency.None, Tenor.Overnight, DayCountConvention.Act360));
        Assert.Throws<ArgumentException>(() => new RateIndex("ESTR", Eur, default, DayCountConvention.Act360));
        Assert.Throws<ArgumentException>(() => new RateIndex("ESTR", Eur, Tenor.Overnight, DayCountConvention.None));
    }
}
