using Njord.Bus.Topics;

namespace Njord.Bus.Tests.Topics;

public sealed class TopicTests
{
    [Theory]
    [InlineData("md")]
    [InlineData("md.quote.1842")]
    [InlineData("_inbox.0f8fad5b")]
    [InlineData("backtest.run-42.progress")]
    public void Valid_topics_are_accepted(string text)
    {
        // When
        var isValid = BusTopic.TryCreate(text, out var topic);

        // Then
        Assert.True(isValid);
        Assert.Equal(text, topic.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("md..quote")]
    [InlineData(".md")]
    [InlineData("md.")]
    [InlineData("md.*")]
    [InlineData("md.>")]
    [InlineData("md quote")]
    [InlineData("md.é")]
    public void Invalid_topics_are_rejected(string text)
    {
        // When / Then
        Assert.False(BusTopic.TryCreate(text, out _));
        Assert.Throws<ArgumentException>(() => new BusTopic(text));
    }

    [Fact]
    public void Topic_longer_than_255_characters_is_rejected()
    {
        // Given
        var text = new string('a', BusTopic.MaximumLength + 1);

        // When / Then
        Assert.False(BusTopic.TryCreate(text, out _));
    }

    [Fact]
    public void Segment_is_appended_after_a_dot()
    {
        // When
        var topic = new BusTopic("md.quote").Append("1842");

        // Then
        Assert.Equal(new BusTopic("md.quote.1842"), topic);
    }

    [Theory]
    [InlineData("md.quote.1842", "md.quote.1842", true)]
    [InlineData("md.quote.*", "md.quote.1842", true)]
    [InlineData("md.*.1842", "md.book.1842", true)]
    [InlineData("md.>", "md.quote.1842", true)]
    [InlineData("md.>", "md.quote", true)]
    [InlineData(">", "md", true)]
    [InlineData("md.quote.*", "md.quote", false)]
    [InlineData("md.quote.*", "md.quote.1842.bid", false)]
    [InlineData("md.>", "md", false)]
    [InlineData("md.quote", "md.quote.1842", false)]
    [InlineData("md.quote.1842", "md.quote.184", false)]
    public void Pattern_matches_its_family_of_topics(string pattern, string topic, bool expected)
    {
        // When
        var matches = new TopicPattern(pattern).Matches(new BusTopic(topic));

        // Then
        Assert.Equal(expected, matches);
    }

    [Theory]
    [InlineData("md.>.quote")]
    [InlineData("md..quote")]
    [InlineData("md.qu*")]
    [InlineData("")]
    public void Invalid_patterns_are_rejected(string text)
    {
        // When / Then
        Assert.Throws<ArgumentException>(() => new TopicPattern(text));
    }

    [Fact]
    public void Pattern_matching_does_not_allocate()
    {
        // Given
        var pattern = new TopicPattern("md.*.>");
        var topic = new BusTopic("md.quote.1842");
        pattern.Matches(topic);

        // When
        var before = GC.GetAllocatedBytesForCurrentThread();
        var matches = pattern.Matches(topic);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Then
        Assert.True(matches);
        Assert.Equal(0, allocated);
    }
}
