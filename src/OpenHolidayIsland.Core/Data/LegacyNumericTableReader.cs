using System.Globalization;
using System.Text;

namespace OpenHolidayIsland.Core.Data;

public sealed record LegacyNumericTableRow(
    int LineNumber,
    IReadOnlyList<int> Values,
    string? Annotation);

public sealed record LegacyNonDataLine(int LineNumber, string Text);

public sealed record LegacyNumericTableDocument(
    IReadOnlyList<LegacyNumericTableRow> Rows,
    IReadOnlyList<LegacyNonDataLine> NonDataLines);

public static class LegacyNumericTableReader
{
    public static LegacyNumericTableDocument Read(
        Stream source,
        Encoding encoding,
        int valueCount)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(encoding);

        using var reader = new StreamReader(
            source,
            encoding,
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 1024,
            leaveOpen: true);

        return Read(reader, valueCount);
    }

    public static LegacyNumericTableDocument Read(TextReader source, int valueCount)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(valueCount);

        var rows = new List<LegacyNumericTableRow>();
        var nonDataLines = new List<LegacyNonDataLine>();
        var lineNumber = 0;
        string? line;

        while ((line = source.ReadLine()) is not null)
        {
            lineNumber++;
            var trimmedLine = line.Trim();
            if (trimmedLine.Length == 0)
            {
                continue;
            }

            var tokens = trimmedLine.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);

            if (!TryParseInteger(tokens[0], out _))
            {
                nonDataLines.Add(new LegacyNonDataLine(lineNumber, line));
                continue;
            }

            if (tokens.Length < valueCount)
            {
                throw InvalidRecord(lineNumber, valueCount);
            }

            var values = new int[valueCount];
            for (var index = 0; index < valueCount; index++)
            {
                if (!TryParseInteger(tokens[index], out values[index]))
                {
                    throw InvalidRecord(lineNumber, valueCount);
                }
            }

            var annotation = tokens.Length == valueCount
                ? null
                : string.Join(' ', tokens.Skip(valueCount));

            rows.Add(new LegacyNumericTableRow(
                lineNumber,
                Array.AsReadOnly(values),
                annotation));
        }

        return new LegacyNumericTableDocument(
            rows.AsReadOnly(),
            nonDataLines.AsReadOnly());
    }

    private static bool TryParseInteger(string token, out int value) =>
        int.TryParse(
            token,
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out value);

    private static FormatException InvalidRecord(int lineNumber, int valueCount) =>
        new($"Invalid numeric table record at line {lineNumber}; expected {valueCount} integer values.");
}
