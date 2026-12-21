using System.Globalization;
using System.Text.Json;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>Reading the fields of the results of Massive into the exact types of Njord.</summary>
internal static class MassiveJson
{
    private const long NanosecondsPerMillisecond = 1_000_000;

    /// <summary>The results of a page, empty when the page has none.</summary>
    public static IEnumerable<JsonElement> Results(JsonElement page)
    {
        if (!page.TryGetProperty("results", out var results) || results.ValueKind == JsonValueKind.Null)
        {
            return [];
        }

        if (results.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The results of Massive are not an array.");
        }

        return results.EnumerateArray();
    }

    /// <summary>The address of the next page, or null.</summary>
    public static Uri? NextPage(JsonElement page)
    {
        if (!page.TryGetProperty("next_url", out var next) || next.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = next.GetString();
        if (string.IsNullOrEmpty(text) || !Uri.TryCreate(text, UriKind.Absolute, out var address))
        {
            throw new InvalidDataException($"The next page of Massive, '{text}', is not an address.");
        }

        return address;
    }

    /// <summary>A time in nanoseconds since the Unix epoch.</summary>
    public static Timestamp ReadNanoseconds(JsonElement result, string field)
        => new(Required(result, field).GetInt64());

    /// <summary>A time in milliseconds since the Unix epoch.</summary>
    public static Timestamp ReadMilliseconds(JsonElement result, string field)
        => new(Required(result, field).GetInt64() * NanosecondsPerMillisecond);

    /// <summary>A price in dollars, rounded to the nanodollar.</summary>
    public static Price ReadPrice(JsonElement result, string field)
        => Price.FromDecimal(decimal.Round(Required(result, field).GetDecimal(), Price.DecimalPlaces));

    /// <summary>A price in dollars, or undefined when Massive gives zero for an empty side of a quote.</summary>
    public static Price ReadPriceOrUndefinedIfZero(JsonElement result, string field)
    {
        if (!result.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null || value.GetDecimal() == 0m)
        {
            return Price.Undefined;
        }

        return ReadPrice(result, field);
    }

    /// <summary>A number of shares, rounded to the millionth; zero when absent.</summary>
    public static Quantity ReadQuantity(JsonElement result, string field)
    {
        if (!result.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return Quantity.Zero;
        }

        decimal shares;
        if (value.ValueKind == JsonValueKind.String)
        {
            shares = decimal.Parse(value.GetString()!, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        else
        {
            shares = value.GetDecimal();
        }

        return Quantity.FromDecimal(decimal.Round(shares, Quantity.DecimalPlaces));
    }

    private static JsonElement Required(JsonElement result, string field)
    {
        if (!result.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.Number)
        {
            throw new InvalidDataException($"A result of Massive has no number '{field}'.");
        }

        return value;
    }
}
