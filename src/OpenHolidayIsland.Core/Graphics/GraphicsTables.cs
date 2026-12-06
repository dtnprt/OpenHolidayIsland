using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Graphics;

/// <summary>
/// One entry of <c>HAUSPOS.DAT</c> (12 integers + optional name). Coordinates refer to the
/// atlas bitmap selected by the owning <see cref="BuildingType.AtlasId"/>; the transparency
/// mask is a black/white silhouette stored at <see cref="MaskX"/>/<see cref="MaskY"/>
/// (black = opaque).
/// </summary>
public sealed record BuildingSprite(
    int Height,
    int Width,
    int X,
    int Y,
    int MaskX,
    int MaskY,
    int LiftY,
    int OffsetX,
    int Owner,
    int Foundation,
    int DrawsGround,
    int SpriteInfo,
    string? Name);

/// <summary>
/// One entry of <c>HAUSNR.DAT</c>. Index equals the building type stored in the building
/// layer of the map (255 = nothing).
/// </summary>
public sealed record BuildingType(
    int Index,
    int Field0,
    int RotatedPartner,
    int FirstSprite,
    int Field3,
    int Field4,
    int Field5,
    int VariantCount,
    int AtlasId,
    string? Name);

/// <summary>Terrain-like tile entry (GROUNPOS/GFXPOS/STRASPOS/FLUSSPOS): height, x, y, width, mask x, mask y.</summary>
public sealed record TileSprite(int Height, int X, int Y, int Width, int MaskX, int MaskY);

/// <summary>
/// One picture of <c>ANIMDAT1.DAT</c> (figures): size, position of the picture and of its mask in the atlas
/// <see cref="Page"/> (same ids as <see cref="AtlasLibrary.AtlasFiles"/>).
/// </summary>
public sealed record AnimationFrame(int Height, int Width, int X, int Y, int MaskX, int MaskY, int Page);

/// <summary>One entry of <c>GROUNDNR.DAT</c>: a shape maps to <see cref="Count"/> variants beginning at <see cref="First"/>.</summary>
public readonly record struct GroundVariantRange(int Count, int First);

public sealed class GraphicsTables
{
    /// <summary>Number of slope shapes per ground type (16 = flat).</summary>
    public const int ShapesPerGroundType = 19;

    public const int FlatShape = 16;

    /// <summary>
    /// Maps the ground type of the map layer to the group (block of 19 shapes) in GROUNDNR.DAT:
    /// 0 sand, 1 grass, 2 ocean/coast, 3 lake (same art as ocean), 4 grass-sand transition.
    /// </summary>
    public static int GroundGroup(int groundType) => groundType switch
    {
        0 => 0,
        1 => 1,
        2 => 2,
        3 => 2,
        4 => 3,
        _ => 4,
    };

    private GraphicsTables(
        IReadOnlyList<BuildingSprite> buildingSprites,
        IReadOnlyList<BuildingType> buildingTypes,
        IReadOnlyList<TileSprite> groundSprites,
        IReadOnlyList<GroundVariantRange> groundRanges,
        IReadOnlyList<TileSprite> roadSprites,
        IReadOnlyList<TileSprite> riverSprites,
        IReadOnlyList<AnimationFrame> animationFrames)
    {
        AnimationFrames = animationFrames;
        BuildingSprites = buildingSprites;
        BuildingTypes = buildingTypes;
        GroundSprites = groundSprites;
        GroundRanges = groundRanges;
        RoadSprites = roadSprites;
        RiverSprites = riverSprites;
        ViewShapes = Identity(ShapesPerGroundType);
        ViewRoads = Identity(roadSprites.Count);
        ViewRivers = Identity(riverSprites.Count);
    }

    /// <summary>
    /// Slope shape seen in each of the four views (<c>DARSTELL.DAT</c> "AnsichtFormkorrektur"):
    /// index = view * 19 + shape.
    /// </summary>
    public IReadOnlyList<int> ViewShapes { get; private set; }

    /// <summary>Road piece (map value - 10) seen in each view ("AnsichtStrassenkorrektur"): index = view * 45 + piece.</summary>
    public IReadOnlyList<int> ViewRoads { get; private set; }

    /// <summary>River piece (map value - 55) seen in each view ("AnsichtFlusskorrektur"): index = view * 40 + piece.</summary>
    public IReadOnlyList<int> ViewRivers { get; private set; }

    /// <summary>A shape, road or river piece of the map as it looks in a view (0..3).</summary>
    public static int InView(IReadOnlyList<int> table, int count, int view, int value) =>
        value >= 0 && value < count && ((view & 3) * count) + value < table.Count ? table[((view & 3) * count) + value] : value;

    private static int[] Identity(int count) => Enumerable.Range(0, Views * count).Select(i => i % count).ToArray();

    private const int Views = 4;

    // DARSTELL.DAT holds the tables as Delphi source: "Name:array[...] of Byte=" followed by the numbers.
    private static int[]? ReadViewTable(string text, string name, int count)
    {
        var at = text.IndexOf(name + ":", StringComparison.Ordinal);
        var start = at < 0 ? -1 : text.IndexOf('=', at);
        if (start < 0)
        {
            return null;
        }

        var values = new List<int>(count);
        foreach (var token in text[(start + 1)..].Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (values.Count == count || !int.TryParse(token, out var value))
            {
                break;
            }

            values.Add(value);
        }

        return values.Count == count && values.All(v => v >= 0 && v < count / Views) ? values.ToArray() : null;
    }

    private void LoadViews(GameDataInstallation installation)
    {
        if (!installation.TryOpenDataFile("DARSTELL.DAT", out var stream) || stream is null)
        {
            return;
        }

        string text;
        using (var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252))
        {
            text = reader.ReadToEnd();
        }

        ViewShapes = ReadViewTable(text, "AnsichtFormkorrektur", Views * ShapesPerGroundType) ?? ViewShapes;
        ViewRoads = ReadViewTable(text, "AnsichtStrassenkorrektur", Views * RoadSprites.Count) ?? ViewRoads;
        ViewRivers = ReadViewTable(text, "AnsichtFlusskorrektur", Views * RiverSprites.Count) ?? ViewRivers;
    }

    /// <summary>The pictures of the moving figures (ANIMDAT1.DAT), index = frame number of a figure.</summary>
    public IReadOnlyList<AnimationFrame> AnimationFrames { get; }

    public IReadOnlyList<BuildingSprite> BuildingSprites { get; }

    public IReadOnlyList<BuildingType> BuildingTypes { get; }

    /// <summary>GROUNPOS.DAT rows.</summary>
    public IReadOnlyList<TileSprite> GroundSprites { get; }

    /// <summary>GROUNDNR.DAT rows; index = ground type * 19 + shape.</summary>
    public IReadOnlyList<GroundVariantRange> GroundRanges { get; }

    /// <summary>First 45 rows of STRASPOS.DAT (map layer value 10..54).</summary>
    public IReadOnlyList<TileSprite> RoadSprites { get; }

    /// <summary>FLUSSPOS.DAT rows (map layer value 55..94).</summary>
    public IReadOnlyList<TileSprite> RiverSprites { get; }

    /// <summary>
    /// Vertical offset (pixels, positive = sprite sticks up) for each of the 19 slope shapes.
    /// Derived from the original: the offset equals the tile sprite height minus 32.
    /// </summary>
    public static int ShapeLift(int shape) => shape switch
    {
        0 => 9,
        1 => -9,
        2 => -9,
        3 => 9,
        4 => 9,
        5 => 0,
        6 => -9,
        7 => 0,
        8 => 18,
        9 => 0,
        10 => -18,
        11 => 0,
        12 => 9,
        13 => 0,
        14 => -9,
        _ => 0,
    };

    public static GraphicsTables Load(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);

        var hausPos = ReadRows(installation, "HAUSPOS.DAT", 12, 673)
            .Select(r => new BuildingSprite(
                r.Values[0], r.Values[1], r.Values[2], r.Values[3], r.Values[4], r.Values[5],
                r.Values[6], r.Values[7], r.Values[8], r.Values[9], r.Values[10], r.Values[11],
                r.Annotation))
            .ToArray();

        var hausNr = ReadRows(installation, "HAUSNR.DAT", 8, 127)
            .Select((r, i) => new BuildingType(
                i, r.Values[0], r.Values[1], r.Values[2], r.Values[3], r.Values[4], r.Values[5],
                r.Values[6], r.Values[7], StripIndexPrefix(r.Annotation)))
            .ToArray();

        var groundPos = ReadTileRows(installation, "GROUNPOS.DAT", 141);
        var groundNr = ReadRows(installation, "GROUNDNR.DAT", 2, 95)
            .Select(r => new GroundVariantRange(r.Values[0], r.Values[1]))
            .ToArray();
        var roads = ReadTileRows(installation, "STRASPOS.DAT", 45);
        var rivers = ReadTileRows(installation, "FLUSSPOS.DAT", 40);

        AnimationFrame[] frames;
        try
        {
            frames = ReadRows(installation, "ANIMDAT1.DAT", 11, 687)
                .Select(r => new AnimationFrame(r.Values[0], r.Values[1], r.Values[2], r.Values[3], r.Values[4], r.Values[5], r.Values[10]))
                .ToArray();
        }
        catch (FileNotFoundException)
        {
            frames = []; // a data set without figures still plays
        }

        var tables = new GraphicsTables(hausPos, hausNr, groundPos, groundNr, roads, rivers, frames);
        tables.LoadViews(installation);
        return tables;
    }

    private static string? StripIndexPrefix(string? annotation)
    {
        if (annotation is null)
        {
            return null;
        }

        var colon = annotation.IndexOf(':');
        return colon >= 0 ? annotation[(colon + 1)..] : annotation;
    }

    private static TileSprite[] ReadTileRows(GameDataInstallation installation, string name, int rowCount) =>
        ReadRows(installation, name, 6, rowCount)
            .Select(r => new TileSprite(
                r.Values[0], r.Values[1], r.Values[2], r.Values[3], r.Values[4], r.Values[5]))
            .ToArray();

    private static IReadOnlyList<LegacyFixedColumnRow> ReadRows(
        GameDataInstallation installation,
        string name,
        int valueCount,
        int rowCount)
    {
        using var stream = installation.OpenDataFile(name);
        return LegacyFixedColumnTableReader.Read(stream, valueCount, rowCount);
    }
}
