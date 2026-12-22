using System.Globalization;

namespace Njord.Connector.OfficialRates;

/// <summary>A line of a published CSV file, read by the names of its columns.</summary>
internal sealed class CsvRow
{
    private readonly IReadOnlyDictionary<string, int> _indexOfColumn;
    private readonly string[] _cells;

    public CsvRow(IReadOnlyDictionary<string, int> indexOfColumn, string[] cells)
    {
        _indexOfColumn = indexOfColumn;
        _cells = cells;
    }

    /// <summary>The text of <paramref name="column"/>.</summary>
    /// <exception cref="InvalidDataException">The file has no such column, or the line is too short.</exception>
    public string Text(string column)
    {
        if (!_indexOfColumn.TryGetValue(column, out var index) || index >= _cells.Length)
        {
            throw new InvalidDataException($"there is no '{column}' in the line '{string.Join(',', _cells)}'.");
        }

        return _cells[index];
    }

    /// <summary>The number in <paramref name="column"/>; null when it was not published (empty, or <c>NA</c>).</summary>
    /// <exception cref="InvalidDataException">The file has no such column.</exception>
    /// <exception cref="FormatException">The cell is not a number.</exception>
    public double? FindNumber(string column)
    {
        var text = Text(column);
        if (text.Length == 0 || text == "NA")
        {
            return null;
        }

        return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>The day in <paramref name="column"/>, written as <paramref name="format"/>.</summary>
    /// <exception cref="FormatException">The cell is not such a day.</exception>
    public DateOnly Day(string column, string format)
        => DateOnly.ParseExact(Text(column), format, CultureInfo.InvariantCulture);
}
