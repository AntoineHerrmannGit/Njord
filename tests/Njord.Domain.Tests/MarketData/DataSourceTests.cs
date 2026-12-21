using Njord.Domain.MarketData;

namespace Njord.Domain.Tests.MarketData;

public sealed class DataSourceTests
{
    [Fact]
    public void Source_is_named()
    {
        Assert.Equal("POLYGON", new DataSource("POLYGON").ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("polygon")]
    [InlineData("MY SOURCE")]
    [InlineData("../ETC")]
    [InlineData("A23456789012345678901234567890123")]
    public void Name_unsafe_in_a_path_is_rejected(string name)
    {
        Assert.Throws<ArgumentException>(() => new DataSource(name));
        Assert.False(DataSource.IsValidName(name));
    }

    [Fact]
    public void Safe_name_is_valid()
    {
        Assert.True(DataSource.IsValidName("MASSIVE"));
        Assert.False(DataSource.IsValidName(null));
    }
}
