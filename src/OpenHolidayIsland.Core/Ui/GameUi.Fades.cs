using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Ui.Windows;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Windows of the modern interface fade in when they open and out when they close (not in the original). Only the
/// game's host turns this on (<see cref="SmoothTransitions"/>), so that pictures made without a screen show the windows
/// at once.
/// </summary>
public sealed partial class GameUi
{
    private const double FadeInSeconds = 0.14;
    private const double FadeOutSeconds = 0.12;

    // Room around a window for its shadow.
    private const int FadeMargin = 18;

    private readonly Dictionary<UiWindow, double> _fadingIn = [];
    private readonly List<(UiRect Pixels, RgbaImage Picture, double Age)> _fadingOut = [];
    private readonly HashSet<UiWindow> _shown = [];

    /// <summary>Set by the game's host: windows fade and the map zoom may glide.</summary>
    public bool SmoothTransitions { get; set; }

    /// <summary>A window is fading in or out.</summary>
    public bool Transitioning => _fadingIn.Count > 0 || _fadingOut.Count > 0;

    private bool Fades => SmoothTransitions && Settings.Modern && Settings.Animations;

    private static bool Fading(UiWindow window) =>
        window.Floating && window is not (MainWindow or BackdropWindow or MovieWindow);

    // 1 when the window is fully there.
    private double FadeOf(UiWindow window)
    {
        if (!Fades || !Fading(window))
        {
            return 1;
        }

        if (_shown.Add(window))
        {
            _fadingIn[window] = 0;
        }

        return _fadingIn.TryGetValue(window, out var age) ? Ease(age / FadeInSeconds) : 1;
    }

    private static double Ease(double t) => t >= 1 ? 1 : 1 - Math.Pow(1 - Math.Max(0, t), 3);

    private void AdvanceFades(double seconds)
    {
        if (_fadingIn.Count == 0 && _fadingOut.Count == 0)
        {
            return;
        }

        foreach (var window in _fadingIn.Keys.ToList())
        {
            var age = _fadingIn[window] + seconds;
            if (age >= FadeInSeconds || !_windows.Contains(window))
            {
                _fadingIn.Remove(window);
            }
            else
            {
                _fadingIn[window] = age;
            }
        }

        for (var i = _fadingOut.Count - 1; i >= 0; i--)
        {
            var ghost = _fadingOut[i];
            if (ghost.Age + seconds >= FadeOutSeconds)
            {
                _fadingOut.RemoveAt(i);
            }
            else
            {
                _fadingOut[i] = ghost with { Age = ghost.Age + seconds };
            }
        }

        Invalidate();
    }

    // A closing window leaves its last picture behind, which fades out over the next frames.
    private void FadeOut(UiWindow window)
    {
        _shown.Remove(window);
        _fadingIn.Remove(window);
        if (!Fades || !Fading(window) || _frame.Width == 0)
        {
            return;
        }

        var pixels = FrameRect(window.Bounds);
        if (pixels.Width <= 0 || pixels.Height <= 0)
        {
            return;
        }

        var picture = new RgbaImage(pixels.Width, pixels.Height);
        for (var y = 0; y < pixels.Height; y++)
        {
            _frame.Pixels.AsSpan((((pixels.Y + y) * _frame.Width) + pixels.X) * 4, pixels.Width * 4)
                .CopyTo(picture.Pixels.AsSpan(y * pixels.Width * 4));
        }

        _fadingOut.Add((pixels, picture, 0));
    }

    // The window with its shadow, in pixels of the frame.
    private UiRect FrameRect(UiRect bounds)
    {
        var scale = Settings.Modern ? PixelScale : 1;
        var grown = new UiRect(bounds.X - FadeMargin, bounds.Y - FadeMargin, bounds.Width + (2 * FadeMargin), bounds.Height + (2 * FadeMargin));
        var left = UiCanvas.ToPixels(grown.X, scale);
        var top = UiCanvas.ToPixels(grown.Y, scale);
        var rect = new UiRect(left, top, UiCanvas.ToPixels(grown.Right, scale) - left, UiCanvas.ToPixels(grown.Bottom, scale) - top);
        return rect.Intersect(new UiRect(0, 0, _frame.Width, _frame.Height));
    }

    private byte[]? Before(UiWindow window, double fade, out UiRect pixels)
    {
        pixels = default;
        if (fade >= 1)
        {
            return null;
        }

        pixels = FrameRect(window.Bounds);
        var copy = new byte[pixels.Width * pixels.Height * 4];
        for (var y = 0; y < pixels.Height; y++)
        {
            _frame.Pixels.AsSpan((((pixels.Y + y) * _frame.Width) + pixels.X) * 4, pixels.Width * 4)
                .CopyTo(copy.AsSpan(y * pixels.Width * 4));
        }

        return copy;
    }

    // Mixes what was under the window back in: the window shows with the share fade.
    private void MixBack(byte[] before, UiRect pixels, double fade)
    {
        var keep = (int)Math.Round((1 - fade) * 256);
        for (var y = 0; y < pixels.Height; y++)
        {
            var row = _frame.Pixels.AsSpan((((pixels.Y + y) * _frame.Width) + pixels.X) * 4, pixels.Width * 4);
            var old = before.AsSpan(y * pixels.Width * 4, pixels.Width * 4);
            for (var i = 0; i < row.Length; i++)
            {
                row[i] = (byte)(row[i] + (((old[i] - row[i]) * keep) >> 8));
            }
        }
    }

    private void DrawGhosts()
    {
        foreach (var (pixels, picture, age) in _fadingOut)
        {
            var show = (int)Math.Round((1 - Ease(age / FadeOutSeconds)) * 256);
            for (var y = 0; y < pixels.Height && pixels.Y + y < _frame.Height; y++)
            {
                var width = Math.Min(pixels.Width, _frame.Width - pixels.X);
                if (width <= 0)
                {
                    break;
                }

                var row = _frame.Pixels.AsSpan((((pixels.Y + y) * _frame.Width) + pixels.X) * 4, width * 4);
                var ghost = picture.Pixels.AsSpan(y * pixels.Width * 4, width * 4);
                for (var i = 0; i < row.Length; i++)
                {
                    row[i] = (byte)(row[i] + (((ghost[i] - row[i]) * show) >> 8));
                }
            }
        }
    }
}
