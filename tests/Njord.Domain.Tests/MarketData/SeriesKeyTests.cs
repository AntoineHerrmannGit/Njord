using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Domain.Tests.MarketData;

public sealed class SeriesKeyTests
{
    private static readonly DataSource _polygon = new("POLYGON");

    [Fact]
    public void Key_names_instrument_type_and_source()
    {
        var key = new SeriesKey(new InstrumentId(1842), MarketDataType.Trades, _polygon);

        Assert.Equal("#1842/trades/POLYGON", key.ToString());
    }

    [Fact]
    public void Same_instrument_from_two_sources_is_two_series()
    {
        var fromPolygon = new SeriesKey(new InstrumentId(1842), MarketDataType.Trades, _polygon);
        var fromImport = new SeriesKey(new InstrumentId(1842), MarketDataType.Trades, new DataSource("CSV"));

        Assert.NotEqual(fromPolygon, fromImport);
    }

    [Fact]
    public void Series_of_no_instrument_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new SeriesKey(InstrumentId.None, MarketDataType.Trades, _polygon));
    }
}
