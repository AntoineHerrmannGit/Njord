using Njord.Contracts.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Host;

/// <summary>A <see cref="LoadHistory"/> command read into domain types; its symbol is not looked up yet.</summary>
/// <param name="LoadId">The load.</param>
/// <param name="Symbol">The symbol of the instrument.</param>
/// <param name="SymbolDay">The day on which the symbol designates it; null for today.</param>
/// <param name="Type">The type of data.</param>
/// <param name="Source">The source.</param>
/// <param name="Days">The days, first and last included.</param>
internal sealed record HistoryLoadCommand(
    Guid LoadId, NjordSymbol Symbol, DateOnly? SymbolDay, MarketDataType Type, DataSource Source, DayRange Days)
{
    /// <summary>The most days one load may ask for: about 30 years, far beyond any provider's history.</summary>
    public const int MaxDays = 11_000;

    /// <summary>Reads <paramref name="command"/>; returns null and why when it cannot be carried out.</summary>
    public static HistoryLoadCommand? TryRead(LoadHistory command, out string? rejection)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!NjordSymbol.TryParse(command.Symbol, out var symbol))
        {
            rejection = $"'{command.Symbol}' is not a Njord symbol, such as EQ:AAPL.US.";
            return null;
        }

        if (!MarketDataType.TryParse(command.DataType, out var type))
        {
            rejection = $"'{command.DataType}' is not a type of market data (trades, quotes, bars-1m…).";
            return null;
        }

        rejection = FindRejection(command);
        if (rejection is not null)
        {
            return null;
        }

        var days = new DayRange(command.FirstDay, command.LastDay);
        return new HistoryLoadCommand(command.LoadId, symbol, command.SymbolDay, type, new DataSource(command.Source), days);
    }

    private static string? FindRejection(LoadHistory command)
    {
        if (command.LoadId == Guid.Empty)
        {
            return "The load has no identifier.";
        }

        if (!DataSource.IsValidName(command.Source))
        {
            return $"'{command.Source}' is not a source name.";
        }

        if (command.LastDay < command.FirstDay)
        {
            return $"The last day {command.LastDay:yyyy-MM-dd} is before the first {command.FirstDay:yyyy-MM-dd}.";
        }

        if (command.LastDay.DayNumber - command.FirstDay.DayNumber >= MaxDays)
        {
            return $"A load covers at most {MaxDays} days.";
        }

        return null;
    }
}
