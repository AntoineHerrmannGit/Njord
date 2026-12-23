using System.Text.Json;
using System.Text.Json.Serialization;

namespace Njord.Storage.Runs;

/// <summary>Writes a value as the text a reader expects, e.g. a date rather than a number of nanoseconds. Write only.</summary>
/// <typeparam name="T">Type of the values.</typeparam>
internal sealed class TextConverter<T> : JsonConverter<T>
{
    private readonly Func<T, string?> _toText;

    public TextConverter(Func<T, string?> toText)
        => _toText = toText;

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => throw new NotSupportedException($"The results of a backtest are not read back as {typeof(T).Name}.");

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => writer.WriteStringValue(_toText(value));
}
