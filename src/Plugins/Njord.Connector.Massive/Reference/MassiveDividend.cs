using System.Text.Json;

namespace Njord.Connector.Massive.Reference;

/// <summary>A cash dividend of <c>stocks/v1/dividends</c>.</summary>
/// <param name="ExDividendDate">The first day traded without the dividend.</param>
/// <param name="PayDate">The day it is paid; null if not told.</param>
/// <param name="CashAmount">The amount per share as declared, not adjusted for later splits.</param>
/// <param name="Currency">Its currency; null if not told.</param>
internal sealed record MassiveDividend(DateOnly ExDividendDate, DateOnly? PayDate, decimal CashAmount, string? Currency)
{
    public static MassiveDividend Read(JsonElement item)
    {
        var day = MassiveReferenceJson.Day(item, "ex_dividend_date") ?? throw new InvalidDataException("A dividend of Massive has no 'ex_dividend_date'.");
        return new MassiveDividend(
            day,
            MassiveReferenceJson.Day(item, "pay_date"),
            MassiveReferenceJson.RequiredNumber(item, "cash_amount"),
            MassiveReferenceJson.Text(item, "currency"));
    }
}
