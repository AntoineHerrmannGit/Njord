using System.Text.Json;
using System.Text.Json.Serialization;

namespace Njord.Backtest.Requests;

/// <summary>Reads the JSON of a <see cref="BacktestRequest"/>. Comments are allowed; a misspelt setting is refused.</summary>
public static class BacktestRequestReader
{
    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    /// <summary>Reads <paramref name="text"/>; returns null and why when it is not a request.</summary>
    public static BacktestRequest? TryRead(string text, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(text);
        problem = null;
        try
        {
            var request = JsonSerializer.Deserialize<BacktestRequest>(text, _options);
            if (request is null)
            {
                problem = "The request is empty.";
            }

            return request;
        }
        catch (JsonException exception)
        {
            problem = $"The request cannot be read: {exception.Message}";
            return null;
        }
    }
}
