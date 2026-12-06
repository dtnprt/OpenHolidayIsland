namespace OpenHolidayIsland.Core.Platform;

/// <summary>Scaling of the game screen into a window.</summary>
/// <param name="Factor">Window pixels per unit of the game screen.</param>
/// <param name="Width">Width of the game screen (at least 640).</param>
/// <param name="Height">Height of the game screen (at least 480).</param>
public readonly record struct ViewScaling(double Factor, int Width, int Height)
{
    public const int MinWidth = 640;
    public const int MinHeight = 480;

    private static readonly double[] Steps = [1, 1.25, 1.5, 1.75, 2, 2.5, 3, 3.5, 4, 5, 6];

    /// <summary>The largest whole factor at which the original screen still fits.</summary>
    public static int LargestWhole(int pixelWidth, int pixelHeight) =>
        Math.Max(1, Math.Min(pixelWidth / MinWidth, pixelHeight / MinHeight));

    /// <summary>The sizes a player can choose for a window of this many pixels.</summary>
    public static IReadOnlyList<double> Choices(int pixelWidth, int pixelHeight) =>
        Steps.Where(s => s == 1 || (s * MinWidth <= pixelWidth && s * MinHeight <= pixelHeight)).ToList();

    /// <summary>
    /// The forced factor of the command line, else the player's choice (<paramref name="wanted"/> above 0, as far
    /// as it fits), else automatically: the original screen with the largest whole factor; the modern interface,
    /// which has room for more, with one step per 900 lines of the window.
    /// </summary>
    public static ViewScaling Fit(int pixelWidth, int pixelHeight, int? forced = null, double wanted = 0, bool modern = false, int linesPerStep = 900)
    {
        var largest = LargestWhole(pixelWidth, pixelHeight);
        var factor = forced is { } f ? Math.Max(1, f)
            : wanted > 0 ? Choices(pixelWidth, pixelHeight).Last(c => c <= Math.Max(1, wanted) + 0.001) // the font has these sizes
            : modern ? Math.Clamp(pixelHeight / Math.Max(1, linesPerStep), 1, largest)
            : largest;
        return new ViewScaling(
            factor, Math.Max(MinWidth, (int)(pixelWidth / factor)), Math.Max(MinHeight, (int)(pixelHeight / factor)));
    }

    /// <summary>Converts a window position in pixels to game screen coordinates.</summary>
    public (int X, int Y) ToScreen(double pixelX, double pixelY)
    {
        var factor = Factor > 0 ? Factor : 1;
        return ((int)Math.Floor(pixelX / factor), (int)Math.Floor(pixelY / factor));
    }
}
