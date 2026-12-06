using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Media;

namespace OpenHolidayIsland.Core.Graphics;

/// <summary>
/// Loads the sprite atlases (BMP) and cuts masked sprites out of them.
/// Original convention: every sprite has a black/white silhouette mask somewhere in the same
/// atlas; mask black = opaque, mask white = transparent (the game blitted AND with the mask, then OR).
/// </summary>
public sealed class AtlasLibrary
{
    /// <summary>Atlas id (field 7 of HAUSNR.DAT) to bitmap file; verified against sprite extents.</summary>
    public static readonly IReadOnlyDictionary<int, string> AtlasFiles = new Dictionary<int, string>
    {
        [0] = "GFXPALM2.BMP",
        [1] = "GFXHAUS1.BMP",
        [2] = "GFXHAUS6.BMP",
        [3] = "GRANIM2.BMP",
        [4] = "GFXHAUS5.BMP",
        [5] = "AUTO.BMP",
        [7] = "GFXGROUN.BMP",
        [9] = "GFXHAUS9.BMP",
        [11] = "GROUNDAN.BMP",
        [15] = "GFXFLUG.BMP",
    };

    /// <summary>Atlas id used for ground / road / river tiles.</summary>
    public const int GroundAtlasId = 7;

    private readonly GameDataInstallation _installation;
    private readonly Dictionary<int, IndexedBitmapImage> _atlases = [];
    private readonly Dictionary<(int, int, int, int, int, int, int), RgbaImage> _sprites = [];

    public AtlasLibrary(GameDataInstallation installation)
    {
        _installation = installation;
    }

    public IndexedBitmapImage GetAtlas(int atlasId)
    {
        if (_atlases.TryGetValue(atlasId, out var cached))
        {
            return cached;
        }

        if (!AtlasFiles.TryGetValue(atlasId, out var file))
        {
            throw new KeyNotFoundException($"Unknown atlas id {atlasId}.");
        }

        using var stream = _installation.Files.OpenRead($"{_installation.RootPrefix}GRAFIK/{file}");
        var image = IndexedBitmapReader.Read(stream);
        _atlases[atlasId] = image;
        return image;
    }

    /// <summary>Cuts a sprite and applies the mask (returns an RGBA image with alpha 0/255).</summary>
    public RgbaImage GetSprite(int atlasId, int x, int y, int width, int height, int maskX, int maskY)
    {
        var key = (atlasId, x, y, width, height, maskX, maskY);
        if (_sprites.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var atlas = GetAtlas(atlasId);
        var image = new RgbaImage(width, height);
        var w = atlas.Header.Width;
        var h = atlas.Header.Height;
        for (var py = 0; py < height; py++)
        {
            for (var px = 0; px < width; px++)
            {
                var sx = x + px;
                var sy = y + py;
                var mx = maskX + px;
                var my = maskY + py;
                if (sx < 0 || sy < 0 || sx >= w || sy >= h || mx < 0 || my < 0 || mx >= w || my >= h)
                {
                    continue;
                }

                var m = atlas.Palette[atlas.GetPixelIndex(my, mx)];
                if (m.Red + m.Green + m.Blue > 3 * 128)
                {
                    continue; // white = transparent
                }

                var c = atlas.Palette[atlas.GetPixelIndex(sy, sx)];
                image.SetPixel(px, py, c.Red, c.Green, c.Blue, 255);
            }
        }

        _sprites[key] = image;
        return image;
    }

    public RgbaImage GetSprite(int atlasId, BuildingSprite s) =>
        GetSprite(atlasId, s.X, s.Y, s.Width, s.Height, s.MaskX, s.MaskY);

    public RgbaImage GetSprite(int atlasId, TileSprite s) =>
        GetSprite(atlasId, s.X, s.Y, s.Width, s.Height, s.MaskX, s.MaskY);
}
