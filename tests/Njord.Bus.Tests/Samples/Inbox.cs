using System.Threading.Channels;

namespace Njord.Bus.Tests.Samples;

/// <summary>Collects what a handler receives, for the test to await it.</summary>
internal sealed class Inbox<T>
{
    private static readonly TimeSpan _safetyTimeout = TimeSpan.FromSeconds(10);

    private readonly Channel<T> _items = Channel.CreateUnbounded<T>();

    public void Add(T item)
        => _items.Writer.TryWrite(item);

    /// <summary>The next item; fails the test if none arrives in a long safety delay.</summary>
    public async Task<T> NextAsync()
    {
        using var timeout = new CancellationTokenSource(_safetyTimeout);
        return await _items.Reader.ReadAsync(timeout.Token);
    }

    /// <summary>The next <paramref name="count"/> items, in arrival order.</summary>
    public async Task<List<T>> NextAsync(int count)
    {
        var items = new List<T>();
        for (var index = 0; index < count; index++)
        {
            items.Add(await NextAsync());
        }

        return items;
    }

    /// <summary>True when nothing is waiting, now.</summary>
    public bool IsEmpty
        => !_items.Reader.TryPeek(out _);
}
