namespace Njord.Worker.Tests;

/// <summary>An input that gives one line, then stays open without giving anything else, as the Host keeps it.</summary>
internal sealed class OpenReader(string line) : TextReader
{
    private bool _isRead;

    public override ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        if (_isRead)
        {
            return new ValueTask<string?>(new TaskCompletionSource<string?>().Task);
        }

        _isRead = true;
        return ValueTask.FromResult<string?>(line);
    }
}
