using System.Reflection;
using Njord.Backtest.Preparation;
using Njord.Backtest.Results;
using Njord.Backtest.Running;
using Njord.Composition;
using Njord.Domain.Time;
using Njord.Engine.Trading;

namespace Njord.Backtest.Requests;

/// <summary>Carries out a backtest from its request to its results on the disk.</summary>
public sealed class BacktestRunner
{
    private readonly BacktestPlanner _planner;
    private readonly BacktestPreparation _preparation;
    private readonly IServiceFactory<string, ITradingAgentFactory> _agents;
    private readonly IBacktestRunStore _runs;
    private readonly IClock _clock;

    /// <summary>Creates the service.</summary>
    public BacktestRunner(
        BacktestPlanner planner,
        BacktestPreparation preparation,
        IServiceFactory<string, ITradingAgentFactory> agents,
        IBacktestRunStore runs,
        IClock clock)
    {
        _planner = planner;
        _preparation = preparation;
        _agents = agents;
        _runs = runs;
        _clock = clock;
    }

    /// <summary>
    /// Runs the backtest that <paramref name="requestText"/> asks and keeps its results as <paramref name="id"/>, or
    /// tells everything that prevents it. An exception of the agent comes out unchanged, and nothing is kept.
    /// </summary>
    /// <param name="id">Identity of the run, see <see cref="BacktestManifest"/>.</param>
    /// <param name="requestText">The JSON of a <see cref="BacktestRequest"/>.</param>
    /// <param name="progress">Told each day the backtest reaches.</param>
    /// <param name="cancellationToken">Stops the backtest; nothing is kept.</param>
    public async Task<BacktestReport> RunAsync(string id, string requestText, IProgress<BacktestProgress>? progress, CancellationToken cancellationToken)
    {
        if (_runs.Contains(id))
        {
            return BacktestReport.Refused([$"A backtest {id} is already kept."]);
        }

        var request = BacktestRequestReader.TryRead(requestText, out var unreadable);
        if (request is null)
        {
            return BacktestReport.Refused([unreadable!]);
        }

        var plan = await _planner.PlanAsync(request, cancellationToken).ConfigureAwait(false);
        if (plan.Definition is null)
        {
            return BacktestReport.Refused(plan.Problems);
        }

        if (!_agents.TryGet(request.Agent, out var agents))
        {
            return BacktestReport.Refused([$"No agent is called '{request.Agent}'; there are: {string.Join(", ", _agents.Keys.Order(StringComparer.Ordinal))}."]);
        }

        var agent = agents.TryCreate(request.Parameters, plan.Definition.Instruments, out var agentProblem);
        if (agent is null)
        {
            return BacktestReport.Refused([agentProblem!]);
        }

        BacktestPreparationResult preparation;
        try
        {
            preparation = await _preparation.PrepareAsync(plan.Definition, cancellationToken).ConfigureAwait(false);
        }
        catch (ArgumentException exception)
        {
            // A setting of the fills or of the commissions is out of range.
            return BacktestReport.Refused([exception.Message]);
        }

        if (preparation.Backtest is null)
        {
            return preparation.Problems.Count > 0 ? BacktestReport.Refused(preparation.Problems) : Lacking(preparation, plan);
        }

        var result = await preparation.Backtest.RunAsync(agent, progress, cancellationToken).ConfigureAwait(false);
        var manifest = new BacktestManifest(id, plan.Definition, request.Agent, request.Parameters, _clock.Now, VersionOfNjord()) { Name = request.Name };
        await _runs.SaveAsync(manifest, result, cancellationToken).ConfigureAwait(false);
        return BacktestReport.Done(result);
    }

    private static BacktestReport Lacking(BacktestPreparationResult preparation, BacktestPlan plan)
    {
        var missing = preparation.Missing
            .Select(history =>
            {
                var (symbol, day) = plan.Symbols[history.Series.Instrument];
                return new MissingSymbolHistory(symbol, day, history);
            })
            .ToList();
        return BacktestReport.Lacking(missing);
    }

    /// <summary>The version of the engine, with the commit it was built from.</summary>
    private static string VersionOfNjord()
        => typeof(BacktestRunner).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
}
