namespace OpenHolidayIsland.Core.Data;

public sealed class LegacyBuildingCatalog
{
    public const int NumericFieldCount = 10;

    private LegacyBuildingCatalog(
        IReadOnlyList<LegacyBuildingDefinition> entries,
        IReadOnlyList<LegacyDataLine> nonDataLines)
    {
        Entries = entries;
        NonDataLines = nonDataLines;
    }

    public IReadOnlyList<LegacyBuildingDefinition> Entries { get; }

    public IReadOnlyList<LegacyDataLine> NonDataLines { get; }

    public static LegacyBuildingCatalog Read(LegacyDataTextDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var entries = new List<LegacyBuildingDefinition>();
        var nonDataLines = new List<LegacyDataLine>();
        foreach (var line in source.Lines)
        {
            if (line.NumericPrefix.Count == 0)
            {
                nonDataLines.Add(line);
                continue;
            }

            if (line.NumericPrefix.Count != NumericFieldCount)
            {
                throw new InvalidDataException(
                    $"Invalid building record at line {line.LineNumber}; expected {NumericFieldCount} numeric fields.");
            }

            var name = line.Remainder.Trim();
            if (name.Length == 0)
            {
                throw new InvalidDataException(
                    $"Building record at line {line.LineNumber} has no name.");
            }

            entries.Add(new LegacyBuildingDefinition(
                entries.Count,
                line.LineNumber,
                Array.AsReadOnly(line.NumericPrefix.ToArray()),
                name));
        }

        if (entries.Count == 0)
        {
            throw new InvalidDataException("Building table contains no records.");
        }

        return new LegacyBuildingCatalog(entries.AsReadOnly(), nonDataLines.AsReadOnly());
    }
}

public sealed class LegacyBuildingDefinition
{
    internal LegacyBuildingDefinition(
        int catalogIndex,
        int sourceLineNumber,
        IReadOnlyList<long> values,
        string name)
    {
        CatalogIndex = catalogIndex;
        SourceLineNumber = sourceLineNumber;
        Values = values;
        Name = name;
    }

    public int CatalogIndex { get; }

    public int SourceLineNumber { get; }

    public IReadOnlyList<long> Values { get; }

    public string Name { get; }

    public long ConstructionDurationWeeks => Values[1];

    public long MonthlyCapacity => Values[3];
}
