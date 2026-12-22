using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Reference;

/// <summary>Turns the splits and dividends of Massive into the corporate actions of an instrument; those it cannot are told.</summary>
internal sealed class MassiveCorporateActionReader
{
    private const string PriceCurrency = "USD";
    private const string StockDividendType = "stock_dividend";

    private readonly InstrumentId _instrument;
    private readonly Timestamp _recordedAt;
    private readonly SkippedItems _skipped = new();

    public MassiveCorporateActionReader(InstrumentId instrument, Timestamp recordedAt)
    {
        _instrument = instrument;
        _recordedAt = recordedAt;
    }

    /// <summary>What was left out, for the user.</summary>
    public IReadOnlyList<string> Warnings
        => _skipped.ToWarnings();

    /// <summary>The splits and stock dividends, at most one of each kind a day.</summary>
    public IReadOnlyList<CorporateAction> ReadSplits(IEnumerable<MassiveSplit> splits)
    {
        var actions = new List<CorporateAction>();
        foreach (var split in splits)
        {
            var action = ReadSplit(split);
            if (action is null)
            {
                _skipped.Add($"Split {split.SplitTo}:{split.SplitFrom} of {split.ExecutionDate:yyyy-MM-dd}: not a ratio Njord can keep.");
            }
            else if (!actions.Any(action.IsSameActionAs))
            {
                actions.Add(action);
            }
        }

        return actions;
    }

    /// <summary>
    /// The cash dividends. Several of one ex-date, such as a regular and a special one, are added up, paid on the latest
    /// of their dates: the price drops by their sum. One without a payment date, or paid before its ex-date as large
    /// special dividends are, counts as paid on its ex-date.
    /// </summary>
    public IReadOnlyList<CorporateAction> ReadDividends(IEnumerable<MassiveDividend> dividends)
    {
        var actions = new List<CorporateAction>();
        foreach (var sameDay in dividends.Where(IsReadable).GroupBy(dividend => dividend.ExDividendDate))
        {
            var amount = new Money(sameDay.Sum(dividend => dividend.CashAmount), new Currency(PriceCurrency));
            var latestPayment = sameDay.Max(dividend => dividend.PayDate);
            var payment = latestPayment is null || latestPayment < sameDay.Key ? sameDay.Key : latestPayment.Value;
            actions.Add(new CashDividend(_instrument, sameDay.Key, _recordedAt, amount, payment));
        }

        return actions;
    }

    private bool IsReadable(MassiveDividend dividend)
    {
        if (dividend.CashAmount <= 0m)
        {
            _skipped.Add($"Dividend of {dividend.ExDividendDate:yyyy-MM-dd}: its amount is {dividend.CashAmount}.");
            return false;
        }

        if (!string.Equals(dividend.Currency ?? PriceCurrency, PriceCurrency, StringComparison.OrdinalIgnoreCase))
        {
            _skipped.Add($"Dividend of {dividend.ExDividendDate:yyyy-MM-dd}: paid in {dividend.Currency}, while the prices are in {PriceCurrency}.");
            return false;
        }

        return true;
    }

    private CorporateAction? ReadSplit(MassiveSplit split)
    {
        if (split.AdjustmentType == StockDividendType && split.SplitTo > split.SplitFrom)
        {
            var newShares = RatioOf(split.SplitTo - split.SplitFrom, split.SplitFrom);
            return newShares is null ? null : new StockDividend(_instrument, split.ExecutionDate, _recordedAt, newShares.Value);
        }

        var ratio = RatioOf(split.SplitTo, split.SplitFrom);
        if (ratio is null || ratio.Value.Received == ratio.Value.Held)
        {
            return null;
        }

        return new Split(_instrument, split.ExecutionDate, _recordedAt, ratio.Value);
    }

    /// <summary>The ratio in whole shares, reduced: 1.5 for 1 is 3:2; null when it does not fit.</summary>
    private static ShareRatio? RatioOf(decimal received, decimal held)
    {
        if (received <= 0m || held <= 0m || received > int.MaxValue || held > int.MaxValue)
        {
            return null;
        }

        while (received != decimal.Truncate(received) || held != decimal.Truncate(held))
        {
            received *= 10m;
            held *= 10m;
            if (received > long.MaxValue || held > long.MaxValue)
            {
                return null;
            }
        }

        var divisor = GreatestCommonDivisor((long)received, (long)held);
        var wholeReceived = (long)received / divisor;
        var wholeHeld = (long)held / divisor;
        if (wholeReceived > int.MaxValue || wholeHeld > int.MaxValue)
        {
            return null;
        }

        return new ShareRatio((int)wholeReceived, (int)wholeHeld);
    }

    private static long GreatestCommonDivisor(long first, long second)
    {
        while (second != 0)
        {
            (first, second) = (second, first % second);
        }

        return first;
    }
}
