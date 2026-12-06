using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Graphics;

/// <summary>A sprite placed in world pixel space (before camera translation).</summary>
public readonly record struct DrawItem(RgbaImage Image, int X, int Y);

/// <summary>
/// Turns the map layers into a back-to-front list of sprites. Frontend independent: the
/// software rasteriser in this assembly, a Godot node or anything else can consume the list.
/// Reverse engineered from the original renderer (rotation 0):
/// tile (row, col) has its top-left at x = 32 * (row - col), y = 16 * (row + col) and is lifted by
/// 9 pixels per height level plus a per-shape lift.
/// </summary>
public sealed class IsoMapRenderer
{
    public const int TileHalfWidth = 32;
    public const int TileHalfHeight = 16;
    public const int HeightStep = 9;
    public const int FirstCell = LegacyMapGrid.FirstPlayableCoordinate;
    public const int LastCell = LegacyMapGrid.LastPlayableCoordinate;

    private const int HeightGrid = 0;
    private const int GroundGrid = 1;
    private const int BuildingGrid = 2;
    private const int ShapeGrid = 3;
    private const int VariantGrid = 4;

    private readonly GameSession _session;
    private readonly GraphicsTables _tables;
    private readonly AtlasLibrary _atlases;

    public IsoMapRenderer(GameSession session, GraphicsTables tables, AtlasLibrary atlases)
    {
        _session = session;
        _tables = tables;
        _atlases = atlases;
    }

    public static (int X, int Y) CellToWorld(int row, int col) =>
        (TileHalfWidth * (row - col), TileHalfHeight * (row + col));

    /// <summary>Inverse of <see cref="CellToWorld"/> for flat ground (the tile centre is at +32/+16).</summary>
    public static (int Row, int Col) WorldToCell(double worldX, double worldY)
    {
        var a = (worldX - TileHalfWidth) / TileHalfWidth;   // row - col
        var b = (worldY - TileHalfHeight) / TileHalfHeight; // row + col
        return ((int)Math.Round((a + b) / 2), (int)Math.Round((b - a) / 2));
    }

    /// <summary>
    /// Finds the cell under a world-space point taking terrain height into account: a raised tile is
    /// drawn 9 px per level higher, so the flat-ground inverse alone would pick a cell too far down.
    /// When several raised tiles overlap the point, the one in front (larger row + col) wins.
    /// </summary>
    public (int Row, int Col) PickCell(double worldX, double worldY)
    {
        var heights = _session.RuntimeGrids[HeightGrid];
        var best = WorldToCell(worldX, worldY);
        var bestSort = int.MinValue;
        var found = false;
        for (var level = 0; level <= 20; level++)
        {
            var (row, col) = WorldToCell(worldX, worldY + (level * HeightStep));
            if (row < FirstCell || col < FirstCell || row > LastCell || col > LastCell)
            {
                continue;
            }

            if (heights.GetValue(row, col) == level && row + col > bestSort)
            {
                best = (row, col);
                bestSort = row + col;
                found = true;
            }
        }

        return found ? best : WorldToCell(worldX, worldY);
    }

    /// <summary>Returns all sprites intersecting the world-space rectangle, back to front.</summary>
    public List<DrawItem> Collect(int viewX, int viewY, int viewWidth, int viewHeight)
    {
        var items = new List<(int Sort, int Sub, DrawItem Item)>();

        // A sprite can reach ~300 px above and ~64 px to the sides of its tile origin.
        for (var row = FirstCell; row <= LastCell; row++)
        {
            // x = 32 * (row - col) and y = 16 * (row + col) bound the visible column range.
            var minCol = Math.Max(FirstCell, row - (int)Math.Floor((viewX + viewWidth + 128) / 32.0) - 1);
            var maxCol = Math.Min(LastCell, row - (int)Math.Ceiling((viewX - 192) / 32.0) + 1);
            minCol = Math.Max(minCol, (int)Math.Floor((viewY - 32) / 16.0) - row - 1);
            maxCol = Math.Min(maxCol, (int)Math.Ceiling((viewY + viewHeight + 300) / 16.0) - row + 1);
            for (var col = minCol; col <= maxCol; col++)
            {
                var (wx, wy) = CellToWorld(row, col);
                if (wx + 64 + 128 < viewX || wx - 128 > viewX + viewWidth ||
                    wy + 32 < viewY || wy - 300 > viewY + viewHeight)
                {
                    continue;
                }

                var sort = row + col;
                var terrainSort = FootprintSort(row, col);
                var sub = 0;
                foreach (var (item, terrain) in CellItems(row, col, wx, wy))
                {
                    // A sprite of a multi-cell building reaches over the ground of the cells in front of it, so the
                    // ground of all its cells is drawn before its first piece.
                    items.Add(terrain && terrainSort < sort ? (terrainSort, sub++ - 1000 + sort, item) : (sort, sub++, item));
                }
            }
        }

        foreach (var (sort, item) in FigureItems(viewX, viewY, viewWidth, viewHeight))
        {
            items.Add((sort, int.MaxValue / 2, item)); // in front of what stands on its own cell
        }

        items.Sort((a, b) =>
        {
            var c = a.Sort.CompareTo(b.Sort);
            return c != 0 ? c : a.Sub.CompareTo(b.Sub);
        });
        return items.Select(i => i.Item).ToList();
    }

    /// <summary>
    /// Sprites of a building as it would look when placed with its top-left cell at (row, col).
    /// Used for the build cursor; draw order is back to front.
    /// </summary>
    public List<DrawItem> PreviewBuilding(int type, int row, int col)
    {
        var result = new List<DrawItem>();
        if (type < 0 || type >= _tables.BuildingTypes.Count)
        {
            return result;
        }

        var info = _tables.BuildingTypes[type];
        int rows = Math.Max(1, info.Field3), cols = Math.Max(1, info.Field4);
        var cells = new List<(int Sort, int Piece, int Row, int Col)>();
        for (var dr = 0; dr < rows; dr++)
        {
            for (var dc = 0; dc < cols; dc++)
            {
                cells.Add(((row + dr) + (col + dc), (dc * rows) + dr, row + dr, col + dc));
            }
        }

        foreach (var cell in cells.OrderBy(c => c.Sort))
        {
            if (cell.Row < FirstCell || cell.Col < FirstCell || cell.Row > LastCell || cell.Col > LastCell)
            {
                continue;
            }

            var index = info.FirstSprite + (cell.Piece % Math.Max(1, info.VariantCount));
            if (index >= _tables.BuildingSprites.Count)
            {
                continue;
            }

            var piece = _tables.BuildingSprites[index];
            var (wx, wy) = CellToWorld(cell.Row, cell.Col);
            result.Add(new DrawItem(
                _atlases.GetSprite(info.AtlasId, piece),
                wx + piece.OffsetX,
                wy - ((BaseLevel(cell.Row, cell.Col) * HeightStep) + piece.LiftY)));
        }

        return result;
    }

    /// <summary>Software rasteriser used by tools and tests.</summary>
    public RgbaImage Render(int viewX, int viewY, int viewWidth, int viewHeight)
    {
        var target = new RgbaImage(viewWidth, viewHeight);
        for (var i = 0; i < target.Pixels.Length; i += 4)
        {
            target.Pixels[i + 3] = 255;
        }

        foreach (var item in Collect(viewX, viewY, viewWidth, viewHeight))
        {
            target.Blit(item.Image, item.X - viewX, item.Y - viewY);
        }

        return target;
    }

    /// <summary>Draw the coloured plot borders of land owners (layer 5 holds the owner 1..8).</summary>
    public bool ShowOwnership { get; set; }

    /// <summary>The moving figures to draw over the map (whales, oil slicks, ...); null = none.</summary>
    public IReadOnlyList<Simulation.Figure>? Figures { get; set; }

    private IEnumerable<(int Sort, DrawItem Item)> FigureItems(int viewX, int viewY, int viewWidth, int viewHeight)
    {
        if (Figures is not { } figures)
        {
            yield break;
        }

        var frames = _tables.AnimationFrames;
        foreach (var figure in figures)
        {
            if ((uint)figure.Frame >= (uint)frames.Count)
            {
                continue;
            }

            var frame = frames[figure.Frame];
            var (wx, wy) = CellToWorld(figure.Row, figure.Col);
            var elevation = figure.Row is >= 1 and <= 249 && figure.Col is >= 1 and <= 249 ? _session.RuntimeGrids[HeightGrid].GetValue(figure.Row, figure.Col) : 0; // ships and planes start at the corners
            int ox = figure.OffsetX - (figure.Centered ? frame.Width / 2 : 0), oy = figure.OffsetY - (figure.Centered ? frame.Height / 2 : 0);
            int x = wx - 32 + ox, y = wy - 25 - (elevation * HeightStep) + oy - figure.Altitude;
            if (x + frame.Width < viewX || x > viewX + viewWidth || y + frame.Height < viewY || y > viewY + viewHeight)
            {
                continue;
            }

            var image = _atlases.GetSprite(frame.Page, frame.X, frame.Y, frame.Width, frame.Height, frame.MaskX, frame.MaskY);
            yield return (figure.Row + figure.Col + (figure.Altitude > 0 ? 60 : 0), new DrawItem(image, x, y));
        }
    }

    private const int OwnerGrid = 5;
    private const int MaxOwner = 8;

    /// <summary>
    /// Owner-coloured V pieces (GFXGROUN x=310, one colour per 16 rows from y=16, silhouette at y=0)
    /// along the two lower edges of a plot's outermost cells.
    /// </summary>
    private IEnumerable<DrawItem> OwnerBorders(int row, int col, int wx, int tileTop)
    {
        var owners = _session.RuntimeGrids[OwnerGrid];
        int owner = owners.GetValue(row, col);
        if (owner < 1 || owner > MaxOwner)
        {
            yield break;
        }

        var y = 16 + ((owner - 1) * 16);
        if (SameOwner(owners, row, col + 1, owner) is false)
        {
            yield return new DrawItem(_atlases.GetSprite(AtlasLibrary.GroundAtlasId, 310, y, 31, 16, 310, 0), wx, tileTop + 16);
        }

        if (SameOwner(owners, row + 1, col, owner) is false)
        {
            yield return new DrawItem(_atlases.GetSprite(AtlasLibrary.GroundAtlasId, 341, y, 31, 16, 341, 0), wx + 31, tileTop + 16);
        }
    }

    private static bool SameOwner(LegacyMapGrid grid, int row, int col, int owner) =>
        row >= FirstCell && col >= FirstCell && row <= LastCell && col <= LastCell &&
        grid.GetValue(row, col) == owner;

    /// <summary>row + col of the first cell of the building covering a cell (the cell's own sum without one).</summary>
    private int FootprintSort(int row, int col)
    {
        int building = _session.RuntimeGrids[BuildingGrid].GetValue(row, col);
        if (building == 0xff || building >= _tables.BuildingTypes.Count)
        {
            return row + col;
        }

        var type = _tables.BuildingTypes[building];
        int rows = Math.Max(1, type.Field3), cols = Math.Max(1, type.Field4);
        var piece = _session.RuntimeGrids[VariantGrid].GetValue(row, col) % (rows * cols);
        return row + col - (piece % rows) - (piece / rows);
    }

    private IEnumerable<(DrawItem Item, bool Terrain)> CellItems(int row, int col, int wx, int wy)
    {
        var grids = _session.RuntimeGrids;
        int elevation = grids[HeightGrid].GetValue(row, col);
        int ground = grids[GroundGrid].GetValue(row, col);
        int building = grids[BuildingGrid].GetValue(row, col);
        int shape = grids[ShapeGrid].GetValue(row, col);
        int variant = grids[VariantGrid].GetValue(row, col);
        if (shape > GraphicsTables.ShapesPerGroundType - 1)
        {
            shape = GraphicsTables.FlatShape;
        }

        var lift = (elevation * HeightStep) + GraphicsTables.ShapeLift(shape);

        BuildingType? type = null;
        BuildingSprite? piece = null;
        if (building != 0xff && building < _tables.BuildingTypes.Count)
        {
            type = _tables.BuildingTypes[building];
            if (type.VariantCount > 0)
            {
                var index = type.FirstSprite + (variant % type.VariantCount);
                if (index < _tables.BuildingSprites.Count)
                {
                    piece = _tables.BuildingSprites[index];
                }
            }
        }

        // Sprites that bring their own ground (DrawsGround == 0) cover the terrain on flat cells. On slopes the terrain
        // shows below the flat sprite; the original filled that gap with a foundation block, we draw the terrain.
        if (piece is null || piece.DrawsGround == 1 || shape != GraphicsTables.FlatShape)
        {
            var groundVariant = piece is null ? variant : variant / Math.Max(1, type!.VariantCount);
            var tile = ResolveTerrain(ground, shape, groundVariant);
            if (tile is not null)
            {
                yield return (new DrawItem(
                    _atlases.GetSprite(AtlasLibrary.GroundAtlasId, tile), wx, wy - lift), true);
            }

            if (ShowOwnership)
            {
                foreach (var border in OwnerBorders(row, col, wx, wy - lift))
                {
                    yield return (border, true);
                }
            }
        }

        if (piece is not null && type is not null)
        {
            var baseLevel = BaseLevel(row, col);
            yield return (new DrawItem(
                _atlases.GetSprite(type.AtlasId, piece),
                wx + piece.OffsetX,
                wy - ((baseLevel * HeightStep) + piece.LiftY)), false);
        }
    }

    private TileSprite? ResolveTerrain(int ground, int shape, int variant)
    {
        if (ground < 10)
        {
            var rangeIndex = (GraphicsTables.GroundGroup(ground) * GraphicsTables.ShapesPerGroundType) + shape;
            if (rangeIndex >= _tables.GroundRanges.Count)
            {
                return null;
            }

            var r = _tables.GroundRanges[rangeIndex];
            var index = r.First + (r.Count > 0 ? variant % r.Count : 0);
            return index < _tables.GroundSprites.Count ? _tables.GroundSprites[index] : null;
        }

        if (ground < 0x37)
        {
            var index = ground - 10;
            return index < _tables.RoadSprites.Count ? _tables.RoadSprites[index] : null;
        }

        if (ground < 0x5f)
        {
            var index = ground - 0x37;
            return index < _tables.RiverSprites.Count ? _tables.RiverSprites[index] : null;
        }

        return null;
    }

    /// <summary>
    /// Sprites of a building on flat ground at height 0 with its top-left cell at (0, 0), including the ground
    /// tiles it needs. Used for the preview of the build window.
    /// </summary>
    public List<DrawItem> ComposeBuilding(int type)
    {
        var result = new List<DrawItem>();
        if (type < 0 || type >= _tables.BuildingTypes.Count)
        {
            return result;
        }

        var info = _tables.BuildingTypes[type];
        int rows = Math.Max(1, info.Field3), cols = Math.Max(1, info.Field4);
        var cells = from dr in Enumerable.Range(0, rows)
                    from dc in Enumerable.Range(0, cols)
                    orderby dr + dc, dr
                    select (Row: dr, Col: dc);
        foreach (var (row, col) in cells)
        {
            var index = info.FirstSprite + (((col * rows) + row) % Math.Max(1, info.VariantCount));
            if (index >= _tables.BuildingSprites.Count)
            {
                continue;
            }

            var piece = _tables.BuildingSprites[index];
            var (wx, wy) = CellToWorld(row, col);
            if (piece.DrawsGround == 1 && ResolveTerrain(1, GraphicsTables.FlatShape, 0) is { } tile)
            {
                result.Add(new DrawItem(_atlases.GetSprite(AtlasLibrary.GroundAtlasId, tile), wx, wy));
            }

            result.Add(new DrawItem(_atlases.GetSprite(info.AtlasId, piece), wx + piece.OffsetX, wy - piece.LiftY));
        }

        return result;
    }

    /// <summary>Highest of the four corner heights of a cell (original FUN_1030_1fdb).</summary>
    private int BaseLevel(int row, int col)
    {
        var g = _session.RuntimeGrids[HeightGrid];
        int best = g.GetValue(row, col);
        if (row > FirstCell) best = Math.Max(best, g.GetValue(row - 1, col));
        if (col > FirstCell) best = Math.Max(best, g.GetValue(row, col - 1));
        if (row > FirstCell && col > FirstCell) best = Math.Max(best, g.GetValue(row - 1, col - 1));
        return best;
    }
}
