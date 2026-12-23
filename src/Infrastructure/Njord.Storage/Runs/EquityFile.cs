using Njord.Backtest.Results;
using Njord.Storage.MarketData;
using ParquetSharp;

namespace Njord.Storage.Runs;

/// <summary>The daily values of a backtest in a Parquet file, one row a day.</summary>
internal static class EquityFile
{
    private const int AmountDecimals = 6;

    public static void Write(Stream stream, IReadOnlyList<EquityPoint> equity)
    {
        Column[] columns =
        [
            new Column<Date>("day"),
            AmountColumn("equity"),
            AmountColumn("cash"),
            AmountColumn("gross_exposure"),
            AmountColumn("net_exposure"),
            AmountColumn("traded_value"),
            AmountColumn("fees"),
            new Column<bool>("is_complete"),
        ];
        using var properties = ParquetColumns.Properties();
        using var file = new ParquetFileWriter(stream, columns, LogicalTypeFactory.Default, properties, new Dictionary<string, string>(), leaveOpen: true);
        using (var rowGroup = file.AppendRowGroup())
        {
            WriteColumn(rowGroup, equity, point => new Date(point.Day.Year, point.Day.Month, point.Day.Day));
            WriteColumn(rowGroup, equity, point => Round(point.Equity));
            WriteColumn(rowGroup, equity, point => Round(point.Cash));
            WriteColumn(rowGroup, equity, point => Round(point.GrossExposure));
            WriteColumn(rowGroup, equity, point => Round(point.NetExposure));
            WriteColumn(rowGroup, equity, point => Round(point.TradedValue));
            WriteColumn(rowGroup, equity, point => Round(point.Fees));
            WriteColumn(rowGroup, equity, point => point.IsComplete);
        }

        file.Close();
    }

    private static Column<decimal> AmountColumn(string name)
        => new(name, LogicalType.Decimal(29, AmountDecimals));

    private static decimal Round(decimal amount)
        => Math.Round(amount, AmountDecimals, MidpointRounding.AwayFromZero);

    private static void WriteColumn<TValue>(RowGroupWriter rowGroup, IReadOnlyList<EquityPoint> equity, Func<EquityPoint, TValue> valueOf)
    {
        using var writer = rowGroup.NextColumn().LogicalWriter<TValue>();
        writer.WriteBatch(equity.Select(valueOf).ToArray());
    }
}
