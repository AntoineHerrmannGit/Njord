using System.Globalization;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>The first page of the tick endpoints (trades, quotes): a period in nanoseconds, in time order, 50 000 a page.</summary>
internal static class TickPages
{
    /// <summary>The largest page Massive serves.</summary>
    public const int PageSize = 50_000;

    public static string First(string endpoint, string code, Timestamp from, Timestamp until)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{endpoint}/{Uri.EscapeDataString(code)}?timestamp.gte={from.Nanoseconds}&timestamp.lt={until.Nanoseconds}&order=asc&sort=timestamp&limit={PageSize}");

    /// <summary>The same page of the endpoints of futures, which write the order as <c>timestamp.asc</c>.</summary>
    public static string FirstOfFuture(string endpoint, string code, Timestamp from, Timestamp until)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{endpoint}/{Uri.EscapeDataString(code)}?timestamp.gte={from.Nanoseconds}&timestamp.lt={until.Nanoseconds}&sort=timestamp.asc&limit={PageSize}");
}
