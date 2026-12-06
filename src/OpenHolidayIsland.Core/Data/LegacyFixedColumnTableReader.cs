using System.Globalization;
using System.Text;

namespace OpenHolidayIsland.Core.Data;

public sealed record LegacyFixedColumnRow(int LineNumber, IReadOnlyList<int> Values, string? Annotation);

/// <summary>
/// Reads the original Delphi-style tables: each integer occupies a fixed five character column,
/// the remainder of the line is a free text comment. A column that is not a number (for example
/// when the comment starts early) reads as zero, like the original loader did. Only the first
/// <c>rowCount</c> lines are records; everything after them is documentation.
/// </summary>
public static class LegacyFixedColumnTableReader
{
    public const int ColumnWidth = 5;

    public static IReadOnlyList<LegacyFixedColumnRow> Read(
        Stream source,
        int columnCount,
        int rowCount)
    {
        using var reader = new StreamReader(
            source,
            LegacyTextEncodings.Windows1252,
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: true);

        var rows = new List<LegacyFixedColumnRow>(rowCount);
        string? line;
        var lineNumber = 0;
        while (rows.Count < rowCount && (line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            var values = new int[columnCount];
            for (var i = 0; i < columnCount; i++)
            {
                var start = i * ColumnWidth;
                if (start >= line.Length)
                {
                    break;
                }

                var cell = line.AsSpan(start, Math.Min(ColumnWidth, line.Length - start)).Trim();
                _ = int.TryParse(cell, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out values[i]);
            }

            var textStart = columnCount * ColumnWidth;
            var text = textStart < line.Length ? line[textStart..].Trim() : null;
            rows.Add(new LegacyFixedColumnRow(
                lineNumber,
                Array.AsReadOnly(values),
                string.IsNullOrEmpty(text) ? null : text));
        }

        return rows;
    }
}
