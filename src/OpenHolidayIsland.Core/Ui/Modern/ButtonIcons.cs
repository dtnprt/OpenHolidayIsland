using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Ui.Modern;

/// <summary>The pictures of the original tool bar (BUTTOFF.BMP) without their grey button faces.</summary>
internal sealed class ButtonIcons
{
    public const int Width = 23;
    public const int Height = 23;

    private readonly Dictionary<int, RgbaImage> _icons = [];
    private readonly UiAssets _assets;

    public ButtonIcons(UiAssets assets) => _assets = assets;

    /// <summary>The icon of the button that starts at column <paramref name="offset"/> of BUTTOFF.BMP.</summary>
    public RgbaImage Get(int offset)
    {
        if (_icons.TryGetValue(offset, out var icon))
        {
            return icon;
        }

        var sheet = _assets.Image("BUTTOFF");
        icon = new RgbaImage(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            Buffer.BlockCopy(sheet.Pixels, (((y + 1) * sheet.Width) + offset + 1) * 4, icon.Pixels, y * Width * 4, Width * 4);
        }

        Cut(icon);
        _icons[offset] = icon;
        return icon;
    }

    // The face is removed by filling from the border; its darker grey is the shadow the picture casts.
    private static void Cut(RgbaImage icon)
    {
        const byte Face = 179, Shade = 155;
        bool Grey(int i, byte value) => icon.Pixels[i] == value && icon.Pixels[i + 1] == value && icon.Pixels[i + 2] == value;
        var seen = new bool[Width * Height];
        var open = new Stack<(int X, int Y)>();
        for (var x = 0; x < Width; x++)
        {
            open.Push((x, 0));
            open.Push((x, Height - 1));
        }

        for (var y = 0; y < Height; y++)
        {
            open.Push((0, y));
            open.Push((Width - 1, y));
        }

        while (open.TryPop(out var p))
        {
            if (p.X < 0 || p.Y < 0 || p.X >= Width || p.Y >= Height || seen[(p.Y * Width) + p.X])
            {
                continue;
            }

            var i = ((p.Y * Width) + p.X) * 4;
            if (Grey(i, Face))
            {
                icon.Pixels[i + 3] = 0;
            }
            else if (Grey(i, Shade))
            {
                (icon.Pixels[i], icon.Pixels[i + 1], icon.Pixels[i + 2], icon.Pixels[i + 3]) = (0, 0, 0, 70);
            }
            else
            {
                continue;
            }

            seen[(p.Y * Width) + p.X] = true;
            open.Push((p.X + 1, p.Y));
            open.Push((p.X - 1, p.Y));
            open.Push((p.X, p.Y + 1));
            open.Push((p.X, p.Y - 1));
        }
    }
}
