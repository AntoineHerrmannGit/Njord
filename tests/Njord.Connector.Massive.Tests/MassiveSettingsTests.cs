using System.Collections.Frozen;
using Microsoft.Extensions.Configuration;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Tests;

public sealed class MassiveSettingsTests
{
    [Fact]
    public void Settings_left_out_keep_the_free_plan()
    {
        var options = MassiveSettings.Read(Settings());

        Assert.Equal(MassiveOptions.FreePlan, options);
    }

    [Fact]
    public void Settings_given_replace_the_free_plan()
    {
        var options = MassiveSettings.Read(Settings(
            ("Source", "POLYGON"),
            ("BaseAddress", "https://api.polygon.io"),
            ("apikeysecret", "polygon.key"),
            ("CallsPerMinute", "unlimited"),
            ("SettlingDelay", "01:30:00")));

        Assert.Equal(
            new MassiveOptions(new DataSource("POLYGON"), new Uri("https://api.polygon.io"), "polygon.key", null, TimeSpanNs.FromSeconds(5_400), FrozenDictionary<string, string>.Empty),
            options);
    }

    [Fact]
    public void Index_of_an_option_root_is_the_configured_one_or_the_root_itself()
    {
        var options = MassiveSettings.Read(Settings(("IndexOptionRoots:SPXW", "SPX"), ("IndexOptionRoots:NDXP", "NDX")));

        Assert.Equal("SPX", options.IndexOfOptionRoot("SPXW"));
        Assert.Equal("NDX", options.IndexOfOptionRoot("NDXP"));
        Assert.Equal("RUTW", options.IndexOfOptionRoot("RUTW"));
    }

    [Theory]
    [InlineData("IndexOptionRoots:SPXW", "")]
    [InlineData("IndexOptionRoots:SPXW", "I:SPX")]
    [InlineData("IndexOptionRoots:spxw", "SPX")]
    [InlineData("BaseAddress", "http://api.massive.com")]
    [InlineData("BaseAddress", "not an address")]
    [InlineData("CallsPerMinute", "0")]
    [InlineData("CallsPerMinute", "five")]
    [InlineData("SettlingDelay", "-01:00:00")]
    [InlineData("Source", "lower case")]
    public void Malformed_setting_is_refused(string key, string value)
    {
        Assert.ThrowsAny<ArgumentException>(() => MassiveSettings.Read(Settings((key, value))));
    }

    private static IConfiguration Settings(params (string Key, string Value)[] values)
        => new ConfigurationBuilder().AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value))).Build();
}
