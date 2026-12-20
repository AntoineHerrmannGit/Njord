using Njord.Bus.Sockets;

namespace Njord.Bus.Tests.Sockets;

public sealed class SendQueueBudgetTests
{
    private readonly SendQueueBudget _budget = new(new BusQueueLimits { MaximumBytes = 1_000, MaximumMessages = 3 });

    #region Bounds

    [Fact]
    public void Queue_is_full_once_its_bytes_reach_the_bound()
    {
        // Given 900 bytes waiting
        Assert.True(_budget.TryReserve(900));

        // Then 100 more fit, 101 do not
        Assert.False(_budget.TryReserve(101));
        Assert.True(_budget.TryReserve(100));
    }

    [Fact]
    public void Queue_is_full_once_its_messages_reach_the_bound()
    {
        // Given three small messages waiting
        Assert.True(_budget.TryReserve(1));
        Assert.True(_budget.TryReserve(1));
        Assert.True(_budget.TryReserve(1));

        // Then
        Assert.False(_budget.TryReserve(1));
        Assert.Equal(3, _budget.Messages);
        Assert.Equal(3, _budget.Bytes);
    }

    [Fact]
    public void Message_larger_than_the_bound_leaves_when_alone()
    {
        // Then an empty queue admits it, a queue holding anything does not
        Assert.True(_budget.TryReserve(5_000));
        Assert.False(_budget.TryReserve(5_000));
    }

    [Fact]
    public void Control_messages_are_always_admitted()
    {
        // Given a full queue
        Assert.True(_budget.TryReserve(1_000));

        // When
        _budget.Reserve(20);

        // Then
        Assert.Equal(2, _budget.Messages);
        Assert.Equal(1_020, _budget.Bytes);
    }

    #endregion

    #region Waiting senders

    [Fact]
    public async Task Waiting_sender_gets_its_room_once_messages_reached_the_socket()
    {
        // Given a full queue, and a sender waiting
        Assert.True(_budget.TryReserve(1_000));
        var waiting = _budget.ReserveAsync(10, leaveHalf: false, TestContext.Current.CancellationToken).AsTask();
        Assert.False(waiting.IsCompleted);

        // When the queued bytes reach the socket
        _budget.Release(1_000, 1);

        // Then
        Assert.True(await waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal(10, _budget.Bytes);
    }

    [Fact]
    public async Task Waiting_sender_learns_that_the_link_closed()
    {
        // Given a full queue, and a sender waiting
        Assert.True(_budget.TryReserve(1_000));
        var waiting = _budget.ReserveAsync(10, leaveHalf: false, TestContext.Current.CancellationToken).AsTask();

        // When
        _budget.Close();

        // Then
        Assert.False(await waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.False(_budget.TryReserve(1));
    }

    [Fact]
    public async Task Waiting_sender_may_give_up()
    {
        // Given a full queue, and a sender waiting
        Assert.True(_budget.TryReserve(1_000));
        using var giveUp = new CancellationTokenSource();
        var waiting = _budget.ReserveAsync(10, leaveHalf: false, giveUp.Token).AsTask();

        // When
        await giveUp.CancelAsync();

        // Then
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Assert.Equal(1, _budget.Messages);
    }

    #endregion
}
