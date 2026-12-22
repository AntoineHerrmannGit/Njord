namespace Njord.Connector.OfficialRates;

/// <summary>
/// Reads the CSV files of the publishers: lines of cells between commas, some between quotes, after a header that may
/// itself follow a few lines of notes. None of them puts a comma or a line break inside a cell.
/// </summary>
internal static class CsvTable
{
    /// <summary>The lines under the header, which is the first line whose first column is <paramref name="firstColumn"/>.</summary>
    /// <param name="reader">The file.</param>
    /// <param name="firstColumn">The name of the first column.</param>
    /// <param name="columns">The names of the columns, in order.</param>
    /// <exception cref="InvalidDataException">There is no such header: the file is not the one expected.</exception>
    public static IEnumerable<CsvRow> Read(TextReader reader, string firstColumn, out IReadOnlyList<string> columns)
    {
        var header = FindHeader(reader, firstColumn);
        columns = header;
        var indexOfColumn = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < header.Length; index++)
        {
            indexOfColumn[header[index]] = index;
        }

        return ReadRows(reader, indexOfColumn);
    }

    private static string[] FindHeader(TextReader reader, string firstColumn)
    {
        var line = reader.ReadLine();
        while (line is not null)
        {
            var cells = Split(line);
            if (cells[0] == firstColumn)
            {
                return cells;
            }

            line = reader.ReadLine();
        }

        throw new InvalidDataException($"there is no header starting with '{firstColumn}'.");
    }

    private static IEnumerable<CsvRow> ReadRows(TextReader reader, Dictionary<string, int> indexOfColumn)
    {
        var line = reader.ReadLine();
        while (line is not null)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                yield return new CsvRow(indexOfColumn, Split(line));
            }

            line = reader.ReadLine();
        }
    }

    private static string[] Split(string line)
        => line.Split(',').Select(cell => cell.Trim().Trim('"')).ToArray();
}
