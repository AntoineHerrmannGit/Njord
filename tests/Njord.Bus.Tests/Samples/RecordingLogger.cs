using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Njord.Bus.Tests.Samples;

/// <summary>A logger that keeps what is logged, so that a test can wait for an entry and read it.</summary>
internal sealed class RecordingLogger<T> : ILogger<T>
{
    private readonly ConcurrentQueue<(EventId Event, string Message)> _entries = new();

    /// <summary>The messages logged under <paramref name="eventId"/>, in order.</summary>
    public IReadOnlyList<string> MessagesOf(int eventId)
        => _entries.Where(entry => entry.Event.Id == eventId).Select(entry => entry.Message).ToList();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
        => null;

    public bool IsEnabled(LogLevel logLevel)
        => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => _entries.Enqueue((eventId, formatter(state, exception)));
}
