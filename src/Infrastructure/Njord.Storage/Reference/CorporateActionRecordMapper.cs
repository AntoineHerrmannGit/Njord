using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Reference.CorporateActions;

namespace Njord.Storage.Reference;

/// <summary>Turns corporate actions into JSON records and back. Instants keep the precision of a <see cref="DateTime"/>, 100 ns.</summary>
internal static class CorporateActionRecordMapper
{
    private const string SplitKind = "split";
    private const string StockDividendKind = "stockDividend";
    private const string CashDividendKind = "cashDividend";
    private const string SpinOffKind = "spinOff";
    private const string RightsIssueKind = "rightsIssue";

    #region Writing records

    public static CorporateActionRecord ToRecord(CorporateActionEntry entry)
    {
        var record = new CorporateActionRecord
        {
            ExDate = entry.Action.ExDate,
            Origin = entry.Origin.Name,
            RecordedAt = entry.Action.RecordedAt.ToDateTime(),
            WithdrawnAt = entry.WithdrawnAt?.ToDateTime(),
        };
        switch (entry.Action)
        {
            case Split split:
                record.Kind = SplitKind;
                WriteRatio(record, split.Ratio);
                break;
            case StockDividend dividend:
                record.Kind = StockDividendKind;
                WriteRatio(record, dividend.Ratio);
                break;
            case CashDividend dividend:
                record.Kind = CashDividendKind;
                record.Amount = dividend.AmountPerShare.Amount;
                record.Currency = dividend.AmountPerShare.Currency.ToString();
                record.PaymentDate = dividend.PaymentDate;
                break;
            case SpinOff spinOff:
                record.Kind = SpinOffKind;
                record.ReceivedInstrument = spinOff.Received.Value;
                WriteRatio(record, spinOff.Ratio);
                break;
            case RightsIssue rights:
                record.Kind = RightsIssueKind;
                record.ReceivedInstrument = rights.Rights.Value;
                record.SubscriptionPrice = rights.SubscriptionPrice.ToDecimal();
                WriteRatio(record, rights.Subscription);
                break;
            default:
                throw new NotSupportedException($"{entry.Action.GetType().Name} has no JSON form.");
        }

        return record;
    }

    private static void WriteRatio(CorporateActionRecord record, ShareRatio ratio)
    {
        record.Received = ratio.Received;
        record.Held = ratio.Held;
    }

    #endregion

    #region Reading records

    /// <exception cref="InvalidDataException">The record is not a valid action.</exception>
    public static CorporateActionEntry ToEntry(InstrumentId instrument, CorporateActionRecord record, string file)
    {
        try
        {
            var origin = record.Origin is null ? CorporateActionEntry.Manual : new DataSource(record.Origin);
            Timestamp? withdrawnAt = record.WithdrawnAt is null ? null : ToTimestamp(record.WithdrawnAt.Value);
            return new CorporateActionEntry(ToAction(instrument, record), origin, withdrawnAt);
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            throw new InvalidDataException($"{file}: the {record.Kind} of {record.ExDate:yyyy-MM-dd} is not valid: {exception.Message}", exception);
        }
    }

    public static Timestamp ToTimestamp(DateTime time)
        => Timestamp.FromDateTime(time.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : time.ToUniversalTime());

    private static CorporateAction ToAction(InstrumentId instrument, CorporateActionRecord record)
    {
        var recordedAt = record.RecordedAt is null ? Timestamp.UnixEpoch : ToTimestamp(record.RecordedAt.Value);
        switch (record.Kind)
        {
            case SplitKind:
                return new Split(instrument, record.ExDate, recordedAt, ReadRatio(record));
            case StockDividendKind:
                return new StockDividend(instrument, record.ExDate, recordedAt, ReadRatio(record));
            case CashDividendKind:
                var amount = new Money(Required(record.Amount, "amount"), new Currency(record.Currency ?? string.Empty));
                return new CashDividend(instrument, record.ExDate, recordedAt, amount, record.PaymentDate ?? record.ExDate);
            case SpinOffKind:
                var received = new InstrumentId(Required(record.ReceivedInstrument, "receivedInstrument"));
                return new SpinOff(instrument, record.ExDate, recordedAt, received, ReadRatio(record));
            case RightsIssueKind:
                var rights = new InstrumentId(Required(record.ReceivedInstrument, "receivedInstrument"));
                var price = Price.FromDecimal(Required(record.SubscriptionPrice, "subscriptionPrice"));
                return new RightsIssue(instrument, record.ExDate, recordedAt, rights, ReadRatio(record), price);
            default:
                throw new ArgumentException($"'{record.Kind}' is not a kind of corporate action.", nameof(record));
        }
    }

    private static ShareRatio ReadRatio(CorporateActionRecord record)
        => new(Required(record.Received, "received"), Required(record.Held, "held"));

    private static T Required<T>(T? value, string field)
        where T : struct
        => value ?? throw new ArgumentException($"'{field}' is missing.", field);

    #endregion
}
