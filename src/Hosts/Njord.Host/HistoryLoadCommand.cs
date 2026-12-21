using Njord.Contracts.History;
using Njord.Domain.MarketData;

namespace Njord.Host;

/// <summary>A <see cref="LoadHistory"/> command read into the series and days it asks for.</summary>
/// <param name="LoadId">The load.</param>
/// <param name="Series">The series.</param>
/// <param name="Days">The days, first and last included.</param>
internal sealed record HistoryLoadCommand(Guid LoadId, SeriesKey Series, DayRange Days)
{
    /// <summary>The most days one load may ask for: about 30 years, far beyond any provider's history.</summary>
    public const int MaxDays = 11_000;

    /// <summary>Reads <paramref name="command"/>; returns null and why when it cannot be carried out.</summary>
    public static HistoryLoadCommand? TryRead(LoadHistory command, out string? rejection)
    {
        ArgumentNullException.ThrowIfNull(command);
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

        var series = new SeriesKey(command.Instrument, type, new DataSource(command.Source));
        return new HistoryLoadCommand(command.LoadId, series, new DayRange(command.FirstDay, command.LastDay));
    }

    private static string? FindRejection(LoadHistory command)
    {
        if (command.LoadId == Guid.Empty)
        {
            return "The load has no identifier.";
        }

        if (!command.Instrument.IsAssigned)
        {
            return "The instrument is not assigned.";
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
