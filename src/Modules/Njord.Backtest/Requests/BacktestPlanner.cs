using Njord.Backtest.Preparation;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Execution.Simulation;
using Njord.Reference.MarketRules;

namespace Njord.Backtest.Requests;

/// <summary>
/// Turns a <see cref="BacktestRequest"/> into the <see cref="BacktestDefinition"/> it means: finds the instruments by
/// their symbols, with the rules of their markets.
/// </summary>
public sealed class BacktestPlanner
{
    private readonly InstrumentDefinitionReader _instruments;
    private readonly IClock _clock;

    /// <summary>Creates the service.</summary>
    public BacktestPlanner(InstrumentDefinitionReader instruments, IClock clock)
    {
        _instruments = instruments;
        _clock = clock;
    }

    /// <summary>Plans <paramref name="request"/>, or tells everything that is wrong in it.</summary>
    public async Task<BacktestPlan> PlanAsync(BacktestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var problems = new List<string>();
        var symbols = new Dictionary<InstrumentId, (NjordSymbol Symbol, DateOnly Day)>();
        var asOf = request.AsOf is null ? _clock.Now : Timestamp.FromDateTime(request.AsOf.Value.UtcDateTime);
        if (request.LastDay < request.FirstDay)
        {
            problems.Add($"The last day {request.LastDay:yyyy-MM-dd} is before the first {request.FirstDay:yyyy-MM-dd}.");
            return new BacktestPlan(null, symbols, problems);
        }

        var days = new DayRange(request.FirstDay, request.LastDay);
        CheckSettings(request, asOf, problems);
        var instruments = new List<Instrument>();
        var prices = new Dictionary<InstrumentId, SeriesKey>();
        var watched = new List<SeriesKey>();
        var commissions = new Dictionary<InstrumentId, CommissionSchedule>();
        foreach (var asked in request.Instruments)
        {
            var source = ReadSource(asked, request, problems);
            var priceType = ReadType(asked, asked.Prices, problems);
            var watchedTypes = asked.Watched is null
                ? [priceType]
                : asked.Watched.Select(type => ReadType(asked, type, problems)).ToList();
            var instrument = await FindInstrumentAsync(asked, days, symbols, problems, cancellationToken).ConfigureAwait(false);
            if (instrument is null || source is null || priceType is null || watchedTypes.Contains(null))
            {
                continue;
            }

            instruments.Add(instrument);
            prices.Add(instrument.Id, new SeriesKey(instrument.Id, priceType.Value, source.Value));
            watched.AddRange(watchedTypes.OfType<MarketDataType>().Distinct().Select(type => new SeriesKey(instrument.Id, type, source.Value)));
            if (asked.Commission is not null)
            {
                commissions.Add(instrument.Id, asked.Commission);
            }
        }

        if (problems.Count > 0)
        {
            return new BacktestPlan(null, symbols, problems);
        }

        var definition = new BacktestDefinition
        {
            Instruments = instruments,
            PriceSeries = prices,
            WatchedSeries = watched,
            Days = days,
            AsOf = asOf,
            InitialCash = new Money(request.InitialCash, new Currency(request.Currency)),
            Commissions = commissions,
            Fills = request.Fills,
            OrderDelay = new TimeSpanNs(request.OrderDelay.Ticks * TimeSpan.NanosecondsPerTick),
            Derivatives = request.Derivatives,
        };
        return new BacktestPlan(definition, symbols, problems);
    }

    #region Settings

    private void CheckSettings(BacktestRequest request, Timestamp asOf, List<string> problems)
    {
        var end = DayRange.StartOf(request.LastDay.AddDays(1));
        if (end > _clock.Now)
        {
            problems.Add($"The last day {request.LastDay:yyyy-MM-dd} is not over.");
        }
        else if (end > asOf)
        {
            problems.Add($"The last day {request.LastDay:yyyy-MM-dd} was not over at the date of knowledge {asOf}.");
        }

        if (asOf > _clock.Now)
        {
            problems.Add($"The date of knowledge {asOf} is in the future.");
        }

        if (request.InitialCash <= 0m)
        {
            problems.Add("The initial cash must be positive.");
        }

        if (!Currency.TryParse(request.Currency, out _))
        {
            problems.Add($"'{request.Currency}' is not a currency, such as USD.");
        }

        if (request.OrderDelay < TimeSpan.Zero)
        {
            problems.Add("The delay of the orders cannot be negative.");
        }

        if (request.Instruments.Count == 0)
        {
            problems.Add("The backtest has no instrument.");
        }
    }

    private static DataSource? ReadSource(BacktestInstrumentRequest asked, BacktestRequest request, List<string> problems)
    {
        var name = asked.Source ?? request.Source;
        if (name is null)
        {
            problems.Add($"{asked.Symbol} has no source, and the backtest gives none.");
            return null;
        }

        if (!DataSource.IsValidName(name))
        {
            problems.Add($"'{name}' is not a source name.");
            return null;
        }

        return new DataSource(name);
    }

    private static MarketDataType? ReadType(BacktestInstrumentRequest asked, string text, List<string> problems)
    {
        if (MarketDataType.TryParse(text, out var type))
        {
            return type;
        }

        problems.Add($"{asked.Symbol}: '{text}' is not a type of market data (trades, quotes, bars-1m…).");
        return null;
    }

    #endregion

    #region Instruments

    private async Task<Instrument?> FindInstrumentAsync(
        BacktestInstrumentRequest asked,
        DayRange days,
        Dictionary<InstrumentId, (NjordSymbol Symbol, DateOnly Day)> symbols,
        List<string> problems,
        CancellationToken cancellationToken)
    {
        if (!NjordSymbol.TryParse(asked.Symbol, out var symbol))
        {
            problems.Add($"'{asked.Symbol}' is not a Njord symbol, such as EQ:AAPL.US.");
            return null;
        }

        string? rejection = null;
        foreach (var day in DaysToLookUp(symbol, asked.SymbolDay, days))
        {
            var definition = await _instruments.ReadAsync(symbol, day, cancellationToken).ConfigureAwait(false);
            if (definition.Instrument is not null)
            {
                if (symbols.TryAdd(definition.Instrument.Id, (symbol, day)))
                {
                    return definition.Instrument;
                }

                problems.Add($"{symbol} and {symbols[definition.Instrument.Id].Symbol} are the same instrument: keep one.");
                return null;
            }

            // The reason of the first day is the one the user expects.
            rejection ??= definition.Rejection;
        }

        problems.Add(rejection!);
        return null;
    }

    /// <summary>
    /// The day given with the symbol; otherwise the last day, then the first one, for an instrument delisted meanwhile. A
    /// contract may be listed and expire in between: the expiry of an option is in its symbol, and a future still trades
    /// about a month before its delivery.
    /// </summary>
    private static List<DateOnly> DaysToLookUp(NjordSymbol symbol, DateOnly? symbolDay, DayRange days)
    {
        if (symbolDay is not null)
        {
            return [symbolDay.Value];
        }

        var candidates = new List<DateOnly> { days.Last, days.First };
        if (symbol.Class == NjordSymbolClass.Option)
        {
            candidates.Add(OptionCode.Of(symbol).Expiry);
        }
        else if (symbol.Class == NjordSymbolClass.Future)
        {
            var future = FutureCode.Of(symbol);
            candidates.Add(new DateOnly(future.Year, future.Month, 1).AddMonths(-1));
        }

        return candidates.Where(days.Contains).Distinct().ToList();
    }

    #endregion
}
