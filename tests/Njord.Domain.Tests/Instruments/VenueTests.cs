using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class VenueTests
{
    [Theory]
    [InlineData("XNAS")]
    [InlineData("XPAR")]
    [InlineData("BATS")]
    [InlineData("XX10")]
    public void Market_identifier_code_round_trips(string mic)
    {
        var venue = new Venue(mic);

        Assert.True(venue.IsDefined);
        Assert.Equal(mic, venue.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("XNA")]
    [InlineData("XNASD")]
    [InlineData("xnas")]
    [InlineData("XN-S")]
    public void Malformed_code_is_rejected(string mic)
    {
        Assert.Throws<ArgumentException>(() => new Venue(mic));
        Assert.False(Venue.TryParse(mic, out var venue));
        Assert.Equal(Venue.None, venue);
    }

    [Fact]
    public void Venues_are_equal_by_code()
    {
        Assert.Equal(new Venue("XNAS"), new Venue("XNAS"));
        Assert.NotEqual(new Venue("XNAS"), new Venue("XPAR"));
    }

    [Fact]
    public void Default_venue_is_undefined()
    {
        Assert.False(Venue.None.IsDefined);
        Assert.Equal("None", Venue.None.ToString());
    }
}
