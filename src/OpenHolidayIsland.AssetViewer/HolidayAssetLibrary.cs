using System.IO;
using System.Globalization;
using System.Text;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Media;

namespace OpenHolidayIsland.AssetViewer;

public sealed record HolidayAsset(
    int Index,
    int SourceLineNumber,
    string Name,
    IReadOnlyList<long> Values,
    IReadOnlyList<int>? HouseNumberValues,
    int? PositionStartIndex,
    IReadOnlyList<int>? PositionValues);

public sealed record HolidayAtlas(string Name, int Width, int Height);

public sealed record HolidayAssetSummary(
    string InstallationRoot,
    int AssetCount,
    int HouseNumberCount,
    int HousePositionCount,
    IReadOnlyList<HolidayAtlas> Atlases);

public sealed class HolidayAssetLibrary
{
    private static readonly HashSet<string> AdditionalSpriteAtlases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "GFXFLUG.BMP",
            "GFXGROUN.BMP",
            "GFXPALM2.BMP"
        };

    private LibrarySnapshot? _snapshot;

    public bool HasInstallation => Volatile.Read(ref _snapshot) is not null;

    public HolidayAssetSummary Load(string installationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installationPath);

        var installation = GameDataInstallation.Open(installationPath);
        var catalog = LegacyBuildingCatalog.Read(
            GameDataCatalog.Load(installation).GetTable("HAUSDATA.DAT"));
        var houseNumbers = ReadNumericTable(installation, "HAUSNR.DAT", 8, 127);
        var housePositions = ReadPositionTable(installation, "HAUSPOS.DAT");
        var assets = catalog.Entries
            .Select(building =>
            {
                var houseNumber = building.CatalogIndex < houseNumbers.Rows.Count
                    ? houseNumbers.Rows[building.CatalogIndex].Values
                    : null;
                var positionStartIndex = houseNumber is { Count: > 2 }
                    ? houseNumber[2]
                    : (int?)null;
                var positionValues = positionStartIndex is >= 0 &&
                                     positionStartIndex < housePositions.Count
                    ? housePositions[positionStartIndex.Value]
                    : null;

                return new HolidayAsset(
                    building.CatalogIndex,
                    building.SourceLineNumber,
                    building.Name,
                    building.Values,
                    houseNumber,
                    positionStartIndex,
                    positionValues);
            })
            .ToArray();

        var atlases = ReadAtlases(installation);
        var snapshot = new LibrarySnapshot(
            installation,
            Array.AsReadOnly(assets),
            houseNumbers.Rows.Count,
            housePositions.Count,
            atlases);
        Volatile.Write(ref _snapshot, snapshot);

        return CreateSummary(snapshot);
    }

    public IReadOnlyList<HolidayAsset> GetAssets() => GetSnapshot().Assets;

    public HolidayAssetSummary GetSummary() => CreateSummary(GetSnapshot());

    public string ExportCsv()
    {
        var snapshot = GetSnapshot();
        var builder = new StringBuilder();
        var headers = new List<string> { "Index", "Name", "SourceLine" };
        headers.AddRange(Enumerable.Range(0, LegacyBuildingCatalog.NumericFieldCount)
            .Select(index => $"Field{index}"));
        headers.AddRange(Enumerable.Range(0, 8).Select(index => $"HouseNumberField{index}"));
        headers.Add("PositionStartIndex");
        headers.AddRange(Enumerable.Range(0, 12).Select(index => $"HousePositionField{index}"));
        AppendCsvRow(builder, headers);

        foreach (var asset in snapshot.Assets)
        {
            var fields = new List<string>
            {
                asset.Index.ToString(CultureInfo.InvariantCulture),
                asset.Name,
                asset.SourceLineNumber.ToString(CultureInfo.InvariantCulture)
            };
            fields.AddRange(asset.Values.Select(value => value.ToString(CultureInfo.InvariantCulture)));
            fields.AddRange(Enumerable.Range(0, 8)
                .Select(index => FieldValue(asset.HouseNumberValues, index)));
            fields.Add(asset.PositionStartIndex?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
            fields.AddRange(Enumerable.Range(0, 12)
                .Select(index => FieldValue(asset.PositionValues, index)));
            AppendCsvRow(builder, fields);
        }

        return builder.ToString();
    }

    public Stream? OpenAtlas(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var snapshot = GetSnapshot();
        var atlas = snapshot.Atlases.FirstOrDefault(
            item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
        if (atlas is null)
        {
            return null;
        }

        return snapshot.Installation.Files.OpenRead(atlas.RelativePath);
    }

    private static LegacyNumericTableDocument ReadNumericTable(
        GameDataInstallation installation,
        string fileName,
        int fieldCount,
        int? countLineAfterRecordCount = null)
    {
        using var stream = installation.OpenDataFile(fileName);
        if (countLineAfterRecordCount is not null)
        {
            using var reader = new StreamReader(
                stream,
                LegacyTextEncodings.Windows1252,
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true);
            var lines = reader.ReadToEnd()
                .Split(["\r\n", "\n"], StringSplitOptions.None);
            var recordCount = 0;
            var skippedCountLine = false;
            var filteredLines = new List<string>(lines.Length);
            foreach (var line in lines)
            {
                var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (!skippedCountLine &&
                    recordCount == countLineAfterRecordCount &&
                    tokens.Length == 1 &&
                    int.TryParse(tokens[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                {
                    skippedCountLine = true;
                    continue;
                }

                if (tokens.Length >= fieldCount &&
                    tokens.Take(fieldCount).All(token =>
                        int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)))
                {
                    recordCount++;
                }

                filteredLines.Add(line);
            }

            return LegacyNumericTableReader.Read(
                new StringReader(string.Join(Environment.NewLine, filteredLines)),
                fieldCount);
        }

        return LegacyNumericTableReader.Read(stream, LegacyTextEncodings.Windows1252, fieldCount);
    }

    private static IReadOnlyList<IReadOnlyList<int>> ReadPositionTable(
        GameDataInstallation installation,
        string fileName)
    {
        using var stream = installation.OpenDataFile(fileName);
        using var reader = new StreamReader(
            stream,
            LegacyTextEncodings.Windows1252,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true);
        var rows = new List<IReadOnlyList<int>>();
        var lineNumber = 0;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                continue;
            }

            var values = new List<int>();
            foreach (var token in tokens)
            {
                if (!int.TryParse(
                        token,
                        NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture,
                        out var value))
                {
                    break;
                }

                values.Add(value);
            }

            if (values.Count == 0)
            {
                continue;
            }

            if (values.Count is not (11 or 12))
            {
                throw new FormatException(
                    $"Invalid HAUSPOS record at line {lineNumber}; expected 11 or 12 integer values.");
            }

            rows.Add(Array.AsReadOnly(values.ToArray()));
        }

        return Array.AsReadOnly(rows.ToArray());
    }

    private static IReadOnlyList<AtlasEntry> ReadAtlases(GameDataInstallation installation)
    {
        var graphicsDirectory = new[] { "CD/GRAFIK", "GRAFIK" }
            .FirstOrDefault(installation.Files.DirectoryExists);
        if (graphicsDirectory is null)
        {
            return Array.Empty<AtlasEntry>();
        }

        var paths = installation.Files
            .EnumerateFiles(graphicsDirectory, ".BMP")
            .Where(path =>
            {
                var name = Path.GetFileName(path);
                return Path.GetFileNameWithoutExtension(path)
                           .StartsWith("GFXHAUS", StringComparison.OrdinalIgnoreCase) ||
                       AdditionalSpriteAtlases.Contains(name);
            })
            .ToArray();
        var atlases = new List<AtlasEntry>(paths.Length);
        foreach (var path in paths)
        {
            using var stream = installation.Files.OpenRead(path);
            var header = BitmapHeaderReader.Read(stream);
            atlases.Add(new AtlasEntry(
                Path.GetFileName(path),
                path,
                header.Width,
                header.Height));
        }

        return Array.AsReadOnly(atlases.ToArray());
    }

    private static HolidayAssetSummary CreateSummary(LibrarySnapshot snapshot) =>
        new(
            snapshot.Installation.Files.RootPath,
            snapshot.Assets.Count,
            snapshot.HouseNumberCount,
            snapshot.HousePositionCount,
            Array.AsReadOnly(snapshot.Atlases
                .Select(atlas => new HolidayAtlas(atlas.Name, atlas.Width, atlas.Height))
                .ToArray()));

    private LibrarySnapshot GetSnapshot() =>
        Volatile.Read(ref _snapshot) ??
        throw new InvalidOperationException("Load a Holiday Island installation first.");

    private static string FieldValue(IReadOnlyList<int>? values, int index) =>
        values is not null && index < values.Count
            ? values[index].ToString(CultureInfo.InvariantCulture)
            : string.Empty;

    private static void AppendCsvRow(StringBuilder builder, IEnumerable<string> values) =>
        builder.AppendLine(string.Join(',', values.Select(EscapeCsv)));

    private static string EscapeCsv(string value) =>
        $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private sealed record AtlasEntry(string Name, string RelativePath, int Width, int Height);

    private sealed record LibrarySnapshot(
        GameDataInstallation Installation,
        IReadOnlyList<HolidayAsset> Assets,
        int HouseNumberCount,
        int HousePositionCount,
        IReadOnlyList<AtlasEntry> Atlases);
}
