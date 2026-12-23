using Njord.Backtest.Running;

namespace Njord.Worker;

/// <summary>
/// Passes the progress on at most once per interval: a backtest goes through thousands of days a second. The backtest
/// calls it on its own thread.
/// </summary>
internal sealed class ThrottledProgress : IProgress<BacktestProgress>
{
    private readonly Action<BacktestProgress> _pass;
    private readonly TimeSpan _interval;
    private readonly TimeProvider _timeProvider;
    private long _lastPass;

    public ThrottledProgress(Action<BacktestProgress> pass, TimeSpan interval, TimeProvider timeProvider)
    {
        _pass = pass;
        _interval = interval;
        _timeProvider = timeProvider;
        _lastPass = timeProvider.GetTimestamp();
    }

    public void Report(BacktestProgress value)
    {
        if (_timeProvider.GetElapsedTime(_lastPass) < _interval)
        {
            return;
        }

        _lastPass = _timeProvider.GetTimestamp();
        _pass(value);
    }
}
