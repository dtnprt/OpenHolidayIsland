using System.Globalization;
using System.Text;

namespace OpenHolidayIsland.Core.Data;

public sealed record LegacyDataLine(
    int LineNumber,
    string Text,
    IReadOnlyList<long> NumericPrefix,
    string Remainder);

public sealed record LegacyDataTextDocument(IReadOnlyList<LegacyDataLine> Lines);

public static class LegacyDataTextReader
{
    public static LegacyDataTextDocument Read(Stream source, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(encoding);

        using var reader = new StreamReader(
            source,
            encoding,
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 1024,
            leaveOpen: true);

        return Read(reader);
    }

    public static LegacyDataTextDocument Read(TextReader source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var lines = new List<LegacyDataLine>();
        var lineNumber = 0;
        string? text;

        while ((text = source.ReadLine()) is not null)
        {
            lineNumber++;
            var tokens = text.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);
            var numericPrefix = new List<long>();

            foreach (var token in tokens)
            {
                if (!long.TryParse(
                        token,
                        NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture,
                        out var value))
                {
                    break;
                }

                numericPrefix.Add(value);
            }

            var remainder = string.Join(' ', tokens.Skip(numericPrefix.Count));
            lines.Add(new LegacyDataLine(
                lineNumber,
                text,
                numericPrefix.AsReadOnly(),
                remainder));
        }

        return new LegacyDataTextDocument(lines.AsReadOnly());
    }
}
