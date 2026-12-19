using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class InstrumentIdTests
{
    [Fact]
    public void Default_identifier_is_none_and_unassigned()
    {
        Assert.Equal(InstrumentId.None, default);
        Assert.False(InstrumentId.None.IsAssigned);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    public void Only_positive_identifiers_are_assigned(int value, bool expected)
    {
        Assert.Equal(expected, new InstrumentId(value).IsAssigned);
    }

    [Fact]
    public void Text_is_the_value_prefixed_with_a_hash()
    {
        Assert.Equal("#1842", new InstrumentId(1842).ToString());
    }
}
