using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Time;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class CorporateActionHistoryTests
{
    [Fact]
    public void Correction_prevails_only_from_its_recording()
    {
        var history = CorporateActionHistory.Empty
            .Record(Dividend(1.00m, recordedAt: 100))
            .Record(Dividend(1.10m, recordedAt: 200));

        Assert.Equal(Dollars(1.00m), AmountKnownAt(history, 150));
        Assert.Equal(Dollars(1.10m), AmountKnownAt(history, 200));
        Assert.Empty(history.ActionsOn(Share, new Timestamp(99)));
    }

    [Fact]
    public void Actions_are_given_by_ex_date_for_one_instrument()
    {
        var later = new Split(Share, ExDate.AddDays(30), new Timestamp(100), new ShareRatio(2, 1));
        var other = new Split(NewCompany, ExDate, new Timestamp(100), new ShareRatio(2, 1));
        var history = new CorporateActionHistory([later, Dividend(1m, recordedAt: 100), other]);

        var actions = history.ActionsOn(Share, new Timestamp(100));

        Assert.Equal([ExDate, ExDate.AddDays(30)], actions.Select(action => action.ExDate));
    }

    [Fact]
    public void Different_kinds_on_the_same_day_are_different_actions()
    {
        var split = new Split(Share, ExDate, new Timestamp(100), new ShareRatio(2, 1));
        var history = new CorporateActionHistory([split, Dividend(1m, recordedAt: 100)]);

        Assert.Equal(2, history.ActionsOn(Share, new Timestamp(100)).Count);
        Assert.False(split.IsSameActionAs(Dividend(1m, recordedAt: 100)));
    }

    [Fact]
    public void Record_cannot_be_dated_before_the_latest_one()
        => Assert.Throws<ArgumentException>(
            () => CorporateActionHistory.Empty.Record(Dividend(1m, recordedAt: 200)).Record(Dividend(1m, recordedAt: 100)));

    private static CashDividend Dividend(decimal amount, long recordedAt)
        => new(Share, ExDate, new Timestamp(recordedAt), Dollars(amount), PaymentDate);

    private static Money AmountKnownAt(CorporateActionHistory history, long knownAt)
        => Assert.IsType<CashDividend>(Assert.Single(history.ActionsOn(Share, new Timestamp(knownAt)))).AmountPerShare;
}
