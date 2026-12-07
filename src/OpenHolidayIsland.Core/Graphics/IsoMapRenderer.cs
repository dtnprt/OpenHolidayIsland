using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Graphics;

/// <summary>A sprite placed in world pixel space (before camera translation); <paramref name="Tint"/> multiplies its colours.</summary>
public readonly record struct DrawItem(RgbaImage Image, int X, int Y, (float R, float G, float B, float A)? Tint = null);

/// <summary>
/// Turns the map layers into a back-to-front list of sprites. Frontend independent: the
/// software rasteriser in this assembly, a Godot node or anything else can consume the list.
/// Reverse engineered from the original renderer: tile (row, col) of the view has its top-left at
/// x = 32 * (row - col), y = 16 * (row + col) and is lifted by 9 pixels per height level plus a per-shape lift.
/// In the views 1..3 the map is turned by a quarter each (map cell (i, j) is view cell (j, 250 - i) per turn); slope
/// shapes, roads and rivers are corrected by the tables of DARSTELL.DAT and buildings by the original's
/// rotation (1050:0997): the turned partner type of HAUSNR.DAT and a re-numbered piece.
/// Methods with "row, col" take map cells unless they say otherwise; world pixels are those of the view.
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

    private const int LastIndex = LegacyMapGrid.StorageSideLength - 1;

    /// <summary>The view, 0..3: a quarter turn of the map each (the compass of the original).</summary>
    public int Rotation
    {
        get => _rotation;
        set => _rotation = value & 3;
    }

    private int _rotation;

    /// <summary>World pixel of the top-left of a view cell.</summary>
    public static (int X, int Y) CellToWorld(int row, int col) =>
        (TileHalfWidth * (row - col), TileHalfHeight * (row + col));

    /// <summary>World pixel of the top-left of a map cell in the current view.</summary>
    public (int X, int Y) MapCellToWorld(int row, int col)
    {
        var (r, c) = MapToView(row, col);
        return CellToWorld(r, c);
    }

    /// <summary>The map cell drawn at a world point (flat ground).</summary>
    public (int Row, int Col) WorldToMapCell(double worldX, double worldY)
    {
        var (r, c) = WorldToCell(worldX, worldY);
        return ViewToMap(r, c);
    }

    public (int Row, int Col) MapToView(int row, int col)
    {
        for (var r = _rotation; r > 0; r--)
        {
            (row, col) = (col, LastIndex - row);
        }

        return (row, col);
    }

    public (int Row, int Col) ViewToMap(int row, int col)
    {
        for (var r = _rotation; r > 0; r--)
        {
            (row, col) = (LastIndex - col, row);
        }

        return (row, col);
    }

    /// <summary>
    /// A height vertex in view terms. Vertex (a, b) is the lower corner of cell (a, b) in view 0, the one its tile
    /// is lifted by; turned, the lower corner of view cell (I, J) is map vertex (i - 1, j) in view 1 and so on.
    /// </summary>
    public (int Row, int Col) MapVertexToView(int row, int col)
    {
        for (var r = _rotation; r > 0; r--)
        {
            (row, col) = (col, LastIndex - 1 - row);
        }

        return (row, col);
    }

    public (int Row, int Col) ViewVertexToMap(int row, int col)
    {
        for (var r = _rotation; r > 0; r--)
        {
            (row, col) = (LastIndex - 1 - col, row);
        }

        return (row, col);
    }

    /// <summary>Height level a map cell's tile is lifted by in the current view (its lower corner).</summary>
    public int Lift(int row, int col)
    {
        var (r, c) = MapToView(row, col);
        return ViewHeight(r, c);
    }

    private int ViewHeight(int viewRow, int viewCol)
    {
        var (r, c) = ViewVertexToMap(viewRow, viewCol);
        return r is >= FirstCell and <= LastCell && c is >= FirstCell and <= LastCell ? _session.RuntimeGrids[HeightGrid].GetValue(r, c) : 0;
    }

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
        var (row, col) = PickViewCell(worldX, worldY);
        return ViewToMap(row, col);
    }

    private (int Row, int Col) PickViewCell(double worldX, double worldY)
    {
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

            if (ViewHeight(row, col) == level && row + col > bestSort)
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
                var (mapRow, mapCol) = ViewToMap(row, col);
                var terrainSort = FootprintSort(mapRow, mapCol, sort);
                var sub = 0;
                foreach (var (item, terrain) in CellItems(row, col, mapRow, mapCol, wx, wy))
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

        foreach (var cell in cells.OrderBy(c => MapToView(c.Row, c.Col) is var v ? v.Row + v.Col : 0))
        {
            if (cell.Row < FirstCell || cell.Col < FirstCell || cell.Row > LastCell || cell.Col > LastCell
                || Piece(type, cell.Piece) is not ({ } shown, { } piece))
            {
                continue;
            }

            var (wx, wy) = MapCellToWorld(cell.Row, cell.Col);
            result.Add(new DrawItem(
                _atlases.GetSprite(shown.AtlasId, piece),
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

    /// <summary>A colour for the building on a map cell, or null to draw it as it is (colour layers of the modern interface).</summary>
    public Func<int, int, (float R, float G, float B, float A)?>? BuildingTint { get; set; }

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
            var frameIndex = figure.Frame; // the simulation keeps pictures and points for the view (GameState.SetView)
            if ((uint)frameIndex >= (uint)frames.Count)
            {
                continue;
            }

            var frame = frames[frameIndex];
            var (viewRow, viewCol) = MapToView(figure.Row, figure.Col);
            var (wx, wy) = CellToWorld(viewRow, viewCol);
            var elevation = figure.Row is >= 1 and <= 249 && figure.Col is >= 1 and <= 249 ? Lift(figure.Row, figure.Col) : 0; // ships and planes start at the corners
            int ox = figure.OffsetX - (figure.Centered ? frame.Width / 2 : 0), oy = figure.OffsetY - (figure.Centered ? frame.Height / 2 : 0);
            // The original (1088:30BA) takes x - 0x20 and y - 0x19 from a point one column right and one row up of
            // where it puts the tile (1050:245B): an offset counts from the tile's left corner and 9 above its top,
            // as the builder's crane on a site in the original shows. Points on paths (Centered) keep their own origin.
            var (baseX, baseY) = figure.Centered ? (-32, -25) : (0, -HeightStep);
            int x = wx + baseX + ox, y = wy + baseY - (elevation * HeightStep) + oy - figure.Altitude;
            if (x + frame.Width < viewX || x > viewX + viewWidth || y + frame.Height < viewY || y > viewY + viewHeight)
            {
                continue;
            }

            var image = _atlases.GetSprite(frame.Page, frame.X, frame.Y, frame.Width, frame.Height, frame.MaskX, frame.MaskY);
            yield return (viewRow + viewCol + (figure.Altitude > 0 ? 60 : 0), new DrawItem(image, x, y));
        }
    }

    private const int OwnerGrid = 5;
    private const int MaxOwner = 8;

    /// <summary>
    /// Owner-coloured V pieces (GFXGROUN x=310, one colour per 16 rows from y=16, silhouette at y=0)
    /// along the two lower edges of a plot's outermost cells.
    /// </summary>
    private IEnumerable<DrawItem> OwnerBorders(int viewRow, int viewCol, int wx, int tileTop)
    {
        var owners = _session.RuntimeGrids[OwnerGrid];
        var (row, col) = ViewToMap(viewRow, viewCol);
        int owner = owners.GetValue(row, col);
        if (owner < 1 || owner > MaxOwner)
        {
            yield break;
        }

        var y = 16 + ((owner - 1) * 16);
        var (leftRow, leftCol) = ViewToMap(viewRow, viewCol + 1);
        if (SameOwner(owners, leftRow, leftCol, owner) is false)
        {
            yield return new DrawItem(_atlases.GetSprite(AtlasLibrary.GroundAtlasId, 310, y, 31, 16, 310, 0), wx, tileTop + 16);
        }

        var (rightRow, rightCol) = ViewToMap(viewRow + 1, viewCol);
        if (SameOwner(owners, rightRow, rightCol, owner) is false)
        {
            yield return new DrawItem(_atlases.GetSprite(AtlasLibrary.GroundAtlasId, 341, y, 31, 16, 341, 0), wx + 31, tileTop + 16);
        }
    }

    private static bool SameOwner(LegacyMapGrid grid, int row, int col, int owner) =>
        row >= FirstCell && col >= FirstCell && row <= LastCell && col <= LastCell &&
        grid.GetValue(row, col) == owner;

    /// <summary>
    /// View row + col of the first cell of the building covering a map cell (the cell's own sum
    /// <paramref name="sort"/> without one).
    /// </summary>
    private int FootprintSort(int row, int col, int sort)
    {
        int building = _session.RuntimeGrids[BuildingGrid].GetValue(row, col);
        if (building == 0xff || building >= _tables.BuildingTypes.Count)
        {
            return sort;
        }

        var shown = building;
        var piece = Turn(ref shown, _session.RuntimeGrids[VariantGrid].GetValue(row, col));
        if (shown >= _tables.BuildingTypes.Count)
        {
            return sort;
        }

        var type = _tables.BuildingTypes[shown];
        int rows = Math.Max(1, type.Field3), cols = Math.Max(1, type.Field4);
        piece %= rows * cols;
        return sort - (piece % rows) - (piece / rows);
    }

    // Types the original draws the same in every view (1050:0997): nothing special, palms, sites and so on.
    private static readonly int[] Unturned = [0x00, 0x0c, 0x15, 0x1f, 0x24];
    private static readonly int[] BridgePieces = [0, 1, 2, 3, 1, 0, 3, 2, 0, 1, 2, 3, 1, 0, 3, 2];
    private static readonly int[] SeaBridgePieces = [0, 1, 2, 3, 4, 5, 1, 2, 3, 0, 5, 4, 2, 3, 0, 1, 4, 5, 3, 0, 1, 2, 5, 4];
    private static readonly int[] TurnedGroups = [0x58, 0x5c, 0x60, 0x64, 0x68, 0x71, 0x75];

    /// <summary>
    /// The building type and piece shown for a map cell's type and variant in the current view (1050:0997):
    /// the piece is re-numbered for the turned footprint, the type becomes its turned partner.
    /// </summary>
    private int Turn(ref int type, int variant)
    {
        var rot = _rotation;
        if (type == 0x0b)
        {
            return variant is >= 0 and < 4 ? BridgePieces[(rot * 4) + variant] : variant;
        }

        if (type == 0x34)
        {
            return variant is >= 0 and < 6 ? SeaBridgePieces[(rot * 6) + variant] : variant;
        }

        if (rot == 0 || Unturned.Contains(type) || type < 0 || type >= _tables.BuildingTypes.Count)
        {
            return variant;
        }

        var info = _tables.BuildingTypes[type];
        int total = Math.Max(1, info.VariantCount), xb = Math.Max(1, info.Field3), yb = Math.Max(1, info.Field4), i = variant % total;
        var piece = rot switch
        {
            1 => ((xb - 1 - (i % xb)) * yb) + (i / xb),
            2 => (xb * yb) - 1 - i,
            _ => (i % xb * yb) + (yb - 1 - (i / xb)),
        };
        if (rot is 1 or 3)
        {
            type = info.RotatedPartner;
        }

        if (rot is 1 or 2)
        {
            type = type switch { 0x28 => 0x51, 0x2c => 0x53, 0x30 => 0x55, _ => type };
        }

        if (rot is 2 or 3)
        {
            type = type switch { 0x29 => 0x52, 0x2d => 0x54, 0x31 => 0x56, _ => type };
        }

        foreach (var group in TurnedGroups)
        {
            if (type >= group && type < group + 4)
            {
                type = group + ((type - group + rot) % 4);
                break;
            }
        }

        return piece & 0xff;
    }

    /// <summary>Type and sprite of a building's piece (map numbering) in the current view.</summary>
    private (BuildingType? Type, BuildingSprite? Sprite) Piece(int building, int variant)
    {
        var shown = building;
        var piece = Turn(ref shown, variant);
        if (shown < 0 || shown >= _tables.BuildingTypes.Count || _tables.BuildingTypes[shown] is not { VariantCount: > 0 } type)
        {
            return (null, null);
        }

        var index = type.FirstSprite + (piece % type.VariantCount);
        return index < _tables.BuildingSprites.Count ? (type, _tables.BuildingSprites[index]) : (type, null);
    }

    private IEnumerable<(DrawItem Item, bool Terrain)> CellItems(int viewRow, int viewCol, int row, int col, int wx, int wy)
    {
        var grids = _session.RuntimeGrids;
        int elevation = ViewHeight(viewRow, viewCol);
        int ground = grids[GroundGrid].GetValue(row, col);
        int building = grids[BuildingGrid].GetValue(row, col);
        int shape = grids[ShapeGrid].GetValue(row, col);
        int variant = grids[VariantGrid].GetValue(row, col);
        shape = shape > GraphicsTables.ShapesPerGroundType - 1
            ? GraphicsTables.FlatShape
            : GraphicsTables.InView(_tables.ViewShapes, GraphicsTables.ShapesPerGroundType, _rotation, shape);

        var lift = (elevation * HeightStep) + GraphicsTables.ShapeLift(shape);

        BuildingType? type = null;
        BuildingSprite? piece = null;
        if (building != 0xff && building < _tables.BuildingTypes.Count)
        {
            (type, piece) = Piece(building, variant);
            type ??= _tables.BuildingTypes[building];
        }

        // Sprites that bring their own ground (DrawsGround == 0) cover the terrain on flat cells. On slopes the terrain
        // shows below the flat sprite, and a foundation block follows.
        if (piece is null || piece.DrawsGround == 1 || shape != GraphicsTables.FlatShape)
        {
            var groundVariant = piece is null ? variant : variant / Math.Max(1, _tables.BuildingTypes[building].VariantCount);
            var tile = ResolveTerrain(ground, shape, groundVariant);
            if (tile is not null)
            {
                yield return (new DrawItem(
                    _atlases.GetSprite(AtlasLibrary.GroundAtlasId, tile), wx, wy - lift), true);
            }

            if (ShowOwnership)
            {
                foreach (var border in OwnerBorders(viewRow, viewCol, wx, wy - lift))
                {
                    yield return (border, true);
                }
            }
        }

        // On a slope a foundation block from GFXHAUS1 fills the gap below the building (seg11:16CF): 25 lines high, 16 if
        // the front corner of the view is already the highest.
        if (piece is { Foundation: 1 } && shape != GraphicsTables.FlatShape)
        {
            var top = BaseLevel(row, col);
            yield return (new DrawItem(
                _atlases.GetSprite(FoundationAtlas, 186, 70, 62, elevation == top ? 16 : 25, 124, 70),
                wx,
                wy - (top * HeightStep) + 16), true);
        }

        if (piece is not null && type is not null)
        {
            var baseLevel = BaseLevel(row, col);
            yield return (new DrawItem(
                _atlases.GetSprite(type.AtlasId, piece),
                wx + piece.OffsetX,
                wy - ((baseLevel * HeightStep) + piece.LiftY),
                BuildingTint?.Invoke(row, col)), false);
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
            var index = GraphicsTables.InView(_tables.ViewRoads, _tables.RoadSprites.Count, _rotation, ground - 10);
            return index < _tables.RoadSprites.Count ? _tables.RoadSprites[index] : null;
        }

        if (ground < 0x5f)
        {
            var index = GraphicsTables.InView(_tables.ViewRivers, _tables.RiverSprites.Count, _rotation, ground - 0x37);
            return index < _tables.RiverSprites.Count ? _tables.RiverSprites[index] : null;
        }

        return null;
    }

    /// <summary>
    /// Sprites of a building on flat ground at height 0 with its top-left cell at (0, 0), including the ground
    /// tiles it needs. Used for the preview of the build window, which shows the turned partner in the views 1 and 3
    /// as the original does (seg11:0997, part 0).
    /// </summary>
    public List<DrawItem> ComposeBuilding(int type)
    {
        var result = new List<DrawItem>();
        if (type < 0 || type >= _tables.BuildingTypes.Count)
        {
            return result;
        }

        if (_rotation is 1 or 3 && type is not (0x0b or 0x34) && !Unturned.Contains(type)
            && _tables.BuildingTypes[type].RotatedPartner is >= 0 and var partner && partner < _tables.BuildingTypes.Count)
        {
            type = partner;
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
    private const int FoundationAtlas = 1; // GFXHAUS1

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
