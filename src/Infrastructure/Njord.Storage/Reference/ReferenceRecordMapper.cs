using System.Globalization;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;

namespace Njord.Storage.Reference;

/// <summary>
/// Turns entries of the reference into JSON records and back. Validities are whole days, written <c>yyyy-MM-dd</c>, so
/// that the files read and edit well by hand.
/// </summary>
internal static class ReferenceRecordMapper
{
    private const string DayFormat = "yyyy-MM-dd";

    #region Writing records

    public static InstrumentRecord ToRecord(InstrumentEntry entry)
    {
        var identifiers = entry.Identifiers
            .OrderBy(mapping => mapping.Identifier.Scheme == IdentifierScheme.Njord ? 0 : 1)
            .ThenBy(mapping => mapping.Identifier.Scheme.Name, StringComparer.Ordinal)
            .ThenBy(mapping => mapping.Validity.From)
            .Select(ToRecord)
            .ToList();
        return new InstrumentRecord { Id = entry.Id.Value, Name = entry.Name, Identifiers = identifiers };
    }

    private static IdentifierRecord ToRecord(IdentifierMapping mapping)
    {
        return new IdentifierRecord
        {
            Scheme = mapping.Identifier.Scheme.Name,
            Value = mapping.Identifier.Value,
            Venue = mapping.Identifier.Venue?.ToString(),
            From = DayText(mapping.Validity.From),
            Until = mapping.Validity.Until is null ? null : DayText(mapping.Validity.Until.Value),
        };
    }

    private static string DayText(Timestamp time)
    {
        var day = DayRange.DayOf(time);
        if (DayRange.StartOf(day) != time)
        {
            throw new InvalidOperationException($"The reference keeps whole days, not {time}.");
        }

        return day.ToString(DayFormat, CultureInfo.InvariantCulture);
    }

    #endregion

    #region Reading records

    /// <exception cref="InvalidDataException">The record is not a valid instrument.</exception>
    public static InstrumentEntry ToEntry(InstrumentRecord record, string file)
    {
        var id = new InstrumentId(record.Id);
        if (record.Identifiers is null)
        {
            throw new InvalidDataException($"{file}: instrument {record.Id} has no identifiers.");
        }

        try
        {
            var mappings = record.Identifiers.Select(identifier => ToMapping(id, identifier)).ToList();
            return new InstrumentEntry(id, record.Name ?? string.Empty, mappings);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"{file}: instrument {record.Id} is not valid: {exception.Message}", exception);
        }
    }

    private static IdentifierMapping ToMapping(InstrumentId id, IdentifierRecord record)
    {
        var scheme = new IdentifierScheme(record.Scheme ?? string.Empty);
        Venue? venue = record.Venue is null ? null : new Venue(record.Venue);
        var identifier = new InstrumentIdentifier(scheme, record.Value ?? string.Empty, venue);
        var from = DayRange.StartOf(ParseDay(record.From, "from"));
        Timestamp? until = record.Until is null ? null : DayRange.StartOf(ParseDay(record.Until, "until"));
        return new IdentifierMapping(id, identifier, new ValidityPeriod(from, until));
    }

    private static DateOnly ParseDay(string? text, string field)
    {
        if (!DateOnly.TryParseExact(text, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            throw new ArgumentException($"'{text}' is not a day of '{field}' (yyyy-MM-dd).", field);
        }

        return day;
    }

    #endregion
}
