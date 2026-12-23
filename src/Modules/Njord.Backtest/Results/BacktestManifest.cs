using Njord.Backtest.Preparation;
using Njord.Domain.Currencies;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Execution.Simulation;
using Njord.Portfolio.Derivatives;

namespace Njord.Backtest.Results;

/// <summary>What was run, kept beside the results, so that they can be understood and obtained again (BT-08).</summary>
public sealed record BacktestManifest
{
    /// <summary>Creates the manifest of a run of <paramref name="definition"/>.</summary>
    /// <param name="id">Identity of the run, also the name of its folder: letters, digits, <c>-</c> and <c>_</c>.</param>
    /// <param name="definition">What was run.</param>
    /// <param name="agent">Name and version of the agent.</param>
    /// <param name="parameters">The parameters of the agent.</param>
    /// <param name="createdAt">When it was run.</param>
    /// <param name="njordVersion">Version of Njord that ran it.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> cannot name a folder.</exception>
    public BacktestManifest(
        string id,
        BacktestDefinition definition,
        string agent,
        IReadOnlyDictionary<string, string> parameters,
        Timestamp createdAt,
        string njordVersion)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(definition);
        if (!id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            throw new ArgumentException($"'{id}' cannot name a run: only letters, digits, '-' and '_' are allowed.", nameof(id));
        }

        Id = id;
        Agent = agent;
        Parameters = parameters;
        CreatedAt = createdAt;
        NjordVersion = njordVersion;
        FirstDay = definition.Days.First;
        LastDay = definition.Days.Last;
        AsOf = definition.AsOf;
        InitialCash = definition.InitialCash;
        Instruments = definition.Instruments
            .Select(instrument => new InstrumentSummary(
                instrument.Id,
                instrument.Name,
                instrument.AssetClass,
                instrument.Currency,
                definition.PriceSeries[instrument.Id],
                definition.Commissions.GetValueOrDefault(instrument.Id)))
            .ToList();
        WatchedSeries = definition.WatchedSeries;
        Fills = definition.Fills;
        OrderDelay = definition.OrderDelay;
        Derivatives = definition.Derivatives;
    }

    /// <summary>Identity of the run.</summary>
    public string Id { get; }

    /// <summary>What the user calls it; null when it has no name.</summary>
    public string? Name { get; init; }

    /// <summary>Name and version of the agent.</summary>
    public string Agent { get; }

    /// <summary>The parameters of the agent.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; }

    /// <summary>When it was run.</summary>
    public Timestamp CreatedAt { get; }

    /// <summary>Version of Njord that ran it.</summary>
    public string NjordVersion { get; }

    /// <summary>First day, included.</summary>
    public DateOnly FirstDay { get; }

    /// <summary>Last day, included.</summary>
    public DateOnly LastDay { get; }

    /// <summary>Date of knowledge of the data.</summary>
    public Timestamp AsOf { get; }

    /// <summary>The cash at the start.</summary>
    public Money InitialCash { get; }

    /// <summary>The instruments.</summary>
    public IReadOnlyList<InstrumentSummary> Instruments { get; }

    /// <summary>The series the agent saw.</summary>
    public IReadOnlyList<SeriesKey> WatchedSeries { get; }

    /// <summary>How orders were filled.</summary>
    public FillSettings Fills { get; }

    /// <summary>Time an order took to reach the market.</summary>
    public TimeSpanNs OrderDelay { get; }

    /// <summary>How futures and options ended.</summary>
    public DerivativeSettings Derivatives { get; }
}
