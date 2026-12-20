using System.Collections.Concurrent;

namespace Njord.Bus.Tests.Samples;

/// <summary>What a subscription handed to its handler, events and gaps, in order, and a way to wait for the next ones.</summary>
internal sealed class Arrivals : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly ConcurrentQueue<string> _seen = new();
    private readonly SemaphoreSlim _arrived = new(0);

    public IReadOnlyList<string> Seen
        => [.. _seen];

    public ValueTask OnPrice(PriceChanged price, MessageContext context, CancellationToken cancellationToken)
    {
        Add($"price {price.Value}");
        return ValueTask.CompletedTask;
    }

    public ValueTask OnGap(BusGap gap, CancellationToken cancellationToken)
    {
        Add(gap.IsOfOneSource ? $"gap {gap.FirstMissing}-{gap.LastMissing}" : "gap anything");
        return ValueTask.CompletedTask;
    }

    /// <summary>Waits until <paramref name="count"/> items arrived in all.</summary>
    public async Task WaitForAsync(int count)
    {
        while (_seen.Count < count)
        {
            Assert.True(await _arrived.WaitAsync(_patience, TestContext.Current.CancellationToken), $"Only {_seen.Count} of {count} arrived: {string.Join(", ", _seen)}.");
        }
    }

    public void Dispose()
        => _arrived.Dispose();

    private void Add(string item)
    {
        _seen.Enqueue(item);
        _arrived.Release();
    }
}
