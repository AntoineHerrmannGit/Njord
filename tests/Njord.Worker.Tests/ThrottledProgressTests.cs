using Njord.Backtest.Running;

namespace Njord.Worker.Tests;

public sealed class ThrottledProgressTests
{
    [Fact]
    public void Progress_is_passed_once_per_interval_with_the_latest_day()
    {
        var time = new ManualTimeProvider();
        var passed = new List<DateOnly>();
        var progress = new ThrottledProgress(reached => passed.Add(reached.Day), TimeSpan.FromMilliseconds(250), time);
        var monday = new DateOnly(2026, 12, 14);

        for (var day = 0; day < 6; day++)
        {
            progress.Report(new BacktestProgress(monday.AddDays(day), 0d));
            time.Advance(TimeSpan.FromMilliseconds(100));
        }

        Assert.Equal([monday.AddDays(3)], passed);
    }
}
