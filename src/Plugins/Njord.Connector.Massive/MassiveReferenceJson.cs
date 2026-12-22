using System.Globalization;
using System.Text.Json;

namespace Njord.Connector.Massive;

/// <summary>Reads the fields of the reference answers of Massive; a field that breaks the documentation throws <see cref="InvalidDataException"/>.</summary>
internal static class MassiveReferenceJson
{
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>The object <c>results</c> of an answer about one item.</summary>
    public static JsonElement Result(JsonElement answer)
    {
        if (!answer.TryGetProperty("results", out var result) || result.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("The answer of Massive has no object 'results'.");
        }

        return result;
    }

    /// <summary>The text of <paramref name="field"/>; null when it is absent or null.</summary>
    public static string? Text(JsonElement item, string field)
    {
        if (!item.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException($"The field '{field}' of Massive is not a text.");
        }

        return value.GetString();
    }

    /// <summary>The text of <paramref name="field"/>, which must be there.</summary>
    public static string RequiredText(JsonElement item, string field)
    {
        var text = Text(item, field);
        if (string.IsNullOrEmpty(text))
        {
            throw new InvalidDataException($"An item of Massive has no '{field}'.");
        }

        return text;
    }

    /// <summary>The day of <paramref name="field"/>, written <c>yyyy-MM-dd</c>; null when it is absent.</summary>
    public static DateOnly? Day(JsonElement item, string field)
    {
        var text = Text(item, field);
        if (text is null)
        {
            return null;
        }

        if (!DateOnly.TryParseExact(text, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            throw new InvalidDataException($"The field '{field}' of Massive is not a day: '{text}'.");
        }

        return day;
    }

    /// <summary>The number of <paramref name="field"/>, which must be there.</summary>
    public static decimal RequiredNumber(JsonElement item, string field)
    {
        if (!item.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.Number)
        {
            throw new InvalidDataException($"An item of Massive has no number '{field}'.");
        }

        return value.GetDecimal();
    }

    /// <summary>A day written for an address, <c>yyyy-MM-dd</c>.</summary>
    public static string DayText(DateOnly day)
        => day.ToString(DayFormat, CultureInfo.InvariantCulture);
}
