using System.Globalization;
using Njord.Domain.Time;

namespace Njord.Storage.MarketData;

/// <summary>
/// Text forms of a <see cref="Timestamp"/> in the files of the store, to the nanosecond: ISO 8601 in the metadata
/// (<c>2026-12-14T23:00:00.000000123Z</c>), compact in the file names (<c>20261214T230000000000123Z</c>).
/// </summary>
internal static class TimestampText
{
    private const long NanosecondsPerSecond = 1_000_000_000;
    private const string CompactSeconds = "yyyyMMdd'T'HHmmss";
    private const string IsoSeconds = "yyyy-MM-dd'T'HH:mm:ss";

    public static string FormatCompact(Timestamp time)
    {
        var (seconds, fraction) = Split(time);
        var date = DateTime.UnixEpoch.AddSeconds(seconds);
        return string.Create(CultureInfo.InvariantCulture, $"{date.ToString(CompactSeconds, CultureInfo.InvariantCulture)}{fraction:D9}Z");
    }

    public static bool TryParseCompact(string text, out Timestamp time)
        => TryParse(text, CompactSeconds, 15, string.Empty, out time);

    public static string FormatIso(Timestamp time)
    {
        var (seconds, fraction) = Split(time);
        var date = DateTime.UnixEpoch.AddSeconds(seconds);
        return string.Create(CultureInfo.InvariantCulture, $"{date.ToString(IsoSeconds, CultureInfo.InvariantCulture)}.{fraction:D9}Z");
    }

    public static bool TryParseIso(string text, out Timestamp time)
        => TryParse(text, IsoSeconds, 19, ".", out time);

    private static bool TryParse(string text, string secondsFormat, int secondsLength, string separator, out Timestamp time)
    {
        time = default;
        var expectedLength = secondsLength + separator.Length + 9 + 1;
        if (text.Length != expectedLength || text[^1] != 'Z' || !text.AsSpan(secondsLength).StartsWith(separator, StringComparison.Ordinal))
        {
            return false;
        }

        var secondsText = text[..secondsLength];
        var fractionText = text.Substring(secondsLength + separator.Length, 9);
        var isDate = DateTime.TryParseExact(
            secondsText,
            secondsFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var date);
        if (!isDate || !fractionText.All(char.IsAsciiDigit))
        {
            return false;
        }

        var fraction = long.Parse(fractionText, CultureInfo.InvariantCulture);
        time = Timestamp.FromDateTime(date) + new TimeSpanNs(fraction);
        return true;
    }

    private static (long Seconds, long Fraction) Split(Timestamp time)
    {
        var seconds = Math.DivRem(time.Nanoseconds, NanosecondsPerSecond, out var fraction);
        if (fraction < 0)
        {
            seconds--;
            fraction += NanosecondsPerSecond;
        }

        return (seconds, fraction);
    }
}
