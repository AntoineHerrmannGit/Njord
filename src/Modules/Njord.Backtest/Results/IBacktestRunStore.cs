namespace Njord.Backtest.Results;

/// <summary>Where the results of the backtests are kept, such as a folder per run.</summary>
public interface IBacktestRunStore
{
    /// <summary>True when something is already kept as <paramref name="id"/>, even an unfinished run.</summary>
    bool Contains(string id);

    /// <summary>Keeps a run. It is only there for its readers once everything is written.</summary>
    /// <exception cref="IOException">A run of this identity is already kept, or the disk refuses it.</exception>
    Task SaveAsync(BacktestManifest manifest, BacktestResult result, CancellationToken cancellationToken);
}
