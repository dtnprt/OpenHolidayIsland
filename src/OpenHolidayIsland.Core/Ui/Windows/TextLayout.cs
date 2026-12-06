namespace OpenHolidayIsland.Core.Ui;

internal static class TextLayout
{
    public static IEnumerable<string> Wrap(LegacyFont font, string text, int width) => Wrap(font.Measure, text, width);

    public static IEnumerable<string> Wrap(Func<string, int> measure, string text, int width)
    {
        var line = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && measure(candidate) > width)
            {
                yield return line;
                line = word;
            }
            else
            {
                line = candidate;
            }
        }

        if (line.Length > 0)
        {
            yield return line;
        }
    }
}
