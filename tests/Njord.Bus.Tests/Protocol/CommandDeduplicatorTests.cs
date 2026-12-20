using Njord.Bus.Frames;
using Njord.Bus.Protocol;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Protocol;

public sealed class CommandDeduplicatorTests
{
    private static readonly Timestamp _now = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));

    private readonly ManualTimeProvider _time = new();

    #region Copies of a command

    [Fact]
    public async Task Copy_of_a_handled_command_gets_its_reply_without_being_handled()
    {
        // Given a command handled
        var deduplicator = new CommandDeduplicator(CommandDeduplicationLimits.Default, _time);
        var order = Guid.CreateVersion7();
        Assert.True(deduplicator.TryBegin(order, out _));
        var reply = Reply(order);
        deduplicator.Complete(order, reply);

        // When a copy arrives
        var isNew = deduplicator.TryBegin(order, out var earlierReply);

        // Then
        Assert.False(isNew);
        Assert.Same(reply, await earlierReply!.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Copy_arriving_while_the_first_is_handled_waits_for_its_reply()
    {
        // Given a command being handled
        var deduplicator = new CommandDeduplicator(CommandDeduplicationLimits.Default, _time);
        var order = Guid.CreateVersion7();
        Assert.True(deduplicator.TryBegin(order, out _));

        // When a copy arrives, then the first is answered
        Assert.False(deduplicator.TryBegin(order, out var earlierReply));
        Assert.False(earlierReply!.IsCompleted);
        var reply = Reply(order);
        deduplicator.Complete(order, reply);

        // Then
        Assert.Same(reply, await earlierReply.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Command_whose_handling_was_abandoned_is_handled_afresh()
    {
        // Given a command whose handling stopped with its client
        var deduplicator = new CommandDeduplicator(CommandDeduplicationLimits.Default, _time);
        var order = Guid.CreateVersion7();
        Assert.True(deduplicator.TryBegin(order, out _));
        deduplicator.Abandon(order);

        // Then a copy is handled
        Assert.True(deduplicator.TryBegin(order, out _));
    }

    #endregion

    #region Memory

    [Fact]
    public void Commands_older_than_the_maximum_age_are_forgotten()
    {
        // Given a command handled 11 minutes ago, with a memory of 10
        var deduplicator = new CommandDeduplicator(CommandDeduplicationLimits.Default, _time);
        var order = Guid.CreateVersion7();
        Assert.True(deduplicator.TryBegin(order, out _));
        deduplicator.Complete(order, Reply(order));
        _time.Jump(TimeSpan.FromMinutes(11));

        // Then a copy is handled again
        Assert.True(deduplicator.TryBegin(order, out _));
    }

    [Fact]
    public void Oldest_command_is_forgotten_beyond_the_maximum_count()
    {
        // Given a memory of two commands, and three received
        var deduplicator = new CommandDeduplicator(new CommandDeduplicationLimits { MaximumCommands = 2 }, _time);
        var orders = new[] { Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7() };
        foreach (var order in orders)
        {
            Assert.True(deduplicator.TryBegin(order, out _));
            deduplicator.Complete(order, Reply(order));
        }

        // Then the newest are remembered, the first is not
        Assert.False(deduplicator.TryBegin(orders[2], out _));
        Assert.False(deduplicator.TryBegin(orders[1], out _));
        Assert.True(deduplicator.TryBegin(orders[0], out _));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    public void Memory_bounds_must_be_positive(int minutes, int commands)
    {
        // Given
        var limits = new CommandDeduplicationLimits { MaximumAge = TimeSpan.FromMinutes(minutes), MaximumCommands = commands };

        // Then
        Assert.Throws<ArgumentException>(limits.Validate);
    }

    #endregion

    private static BusFrame Reply(Guid order)
        => new(BusEnvelope.Reply(new MessageTypeId(1), new BusTopic("_inbox.strategy"), order, _now), ReadOnlyMemory<byte>.Empty);
}
