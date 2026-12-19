using Njord.Domain.Calendars;
using Njord.Engine.Instruments;
using static Njord.Engine.Tests.Instruments.EngineSamples;

namespace Njord.Engine.Tests.Instruments;

public sealed class TradingCalendarCatalogTests
{
    [Fact]
    public void Equal_calendars_share_one_identifier()
    {
        var catalog = new TradingCalendarCatalog();

        var first = catalog.Register(ChicagoFutures());
        var second = catalog.Register(ChicagoFutures());

        Assert.Equal(new TradingCalendarId(0), first);
        Assert.Equal(first, second);
        Assert.Equal(1, catalog.Build(TradingDay, TradingDay).Count);
    }

    [Fact]
    public void No_calendar_means_continuous_trading()
    {
        var catalog = new TradingCalendarCatalog();

        Assert.Equal(TradingCalendarId.Continuous, catalog.Register(null));
        Assert.Equal(0, catalog.Build(TradingDay, TradingDay).Count);
    }

    [Fact]
    public void Built_set_holds_the_sessions_of_the_requested_days()
    {
        var catalog = new TradingCalendarCatalog();
        var chicago = catalog.Register(ChicagoFutures());

        var sessions = catalog.Build(TradingDay, TradingDay);

        // Friday 18th: from Thursday 17:00 to Friday 16:00 in Chicago, 23:00 to 22:00 UTC.
        Assert.True(sessions.IsOpen(chicago, At(2026, 12, 17, 23, 0)));
        Assert.True(sessions.IsOpen(chicago, At(2026, 12, 18, 21, 59)));
        Assert.False(sessions.IsOpen(chicago, At(2026, 12, 18, 22, 0)));
        Assert.False(sessions.IsOpen(chicago, At(2026, 12, 17, 22, 30)));
    }

    [Fact]
    public void Period_must_not_end_before_it_starts()
        => Assert.Throws<ArgumentException>(() => new TradingCalendarCatalog().Build(TradingDay, TradingDay.AddDays(-1)));
}
