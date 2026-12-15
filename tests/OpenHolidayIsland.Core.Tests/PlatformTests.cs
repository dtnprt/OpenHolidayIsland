using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Platform;
using OpenHolidayIsland.Core.Ui;

namespace OpenHolidayIsland.Core.Tests;

public sealed class PlatformTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public PlatformTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData(1280, 960, 2, 640, 480)]
    [InlineData(1920, 1080, 2, 960, 540)]
    [InlineData(3840, 2160, 4, 960, 540)]
    [InlineData(1000, 700, 1, 1000, 700)]
    [InlineData(320, 200, 1, 640, 480)]
    public void Screen_uses_the_largest_whole_scale(int width, int height, int scale, int screenWidth, int screenHeight)
    {
        Assert.Equal(new ViewScaling(scale, screenWidth, screenHeight), ViewScaling.Fit(width, height));
    }

    [Fact]
    public void Forced_scale_wins_and_positions_are_divided_by_it()
    {
        var view = ViewScaling.Fit(1920, 1440, 1);

        Assert.Equal(new ViewScaling(1, 1920, 1440), view);
        Assert.Equal((50, 25), ViewScaling.Fit(1280, 960).ToScreen(101, 51.5));
    }

    [Theory]
    [InlineData(1920, 1080, 0, 1, 1920, 1080)]
    [InlineData(3584, 2016, 0, 2, 1792, 1008)]
    [InlineData(3584, 2016, 2.5, 2.5, 1433, 806)]
    [InlineData(1920, 1080, 6, 2, 960, 540)]
    public void The_modern_screen_is_sized_by_the_player_or_the_window(
        int width, int height, double wanted, double factor, int screenWidth, int screenHeight)
    {
        var view = ViewScaling.Fit(width, height, null, wanted, modern: true);

        Assert.Equal(new ViewScaling(factor, screenWidth, screenHeight), view);
    }

    [Fact]
    public void At_a_fractional_scale_neighbouring_units_join_without_gaps()
    {
        var frame = new RgbaImage(10, 10);
        var canvas = new UiCanvas(frame, 1.25);

        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                canvas.Pixel(x, y, new UiColor(200, 0, 0));
            }
        }

        Assert.All(Enumerable.Range(0, 100), i => Assert.Equal(200, frame.Pixels[i * 4]));

        var picture = new RgbaImage(8, 8);
        Array.Fill(picture.Pixels, (byte)90);
        canvas.CopyOpaque(picture, 0, 0, 0, 0);
        Assert.All(Enumerable.Range(0, 100), i => Assert.Equal(90, frame.Pixels[i * 4]));
    }

    [Fact]
    public void Scan_lines_darken_the_gaps_between_the_lines_of_a_film()
    {
        var film = new RgbaImage(2, 2);
        Array.Fill(film.Pixels, (byte)200);
        var frame = new RgbaImage(8, 8);

        new UiCanvas(frame).DrawFilm(film, new UiRect(0, 0, 8, 8), FilmFilter.Lines);
        int Red(int y) => frame.Pixels[y * 8 * 4];
        Assert.True(Red(1) > 200 && Red(0) < 180 && Red(3) < 180, $"{Red(0)} {Red(1)} {Red(3)}");

        new UiCanvas(frame).DrawFilm(film, new UiRect(0, 0, 8, 8), FilmFilter.Smooth);
        Assert.All(Enumerable.Range(0, 8), y => Assert.Equal(200, Red(y)));
    }

    [Theory]
    [InlineData(HostKey.A, UiKey.Left)]
    [InlineData(HostKey.Space, UiKey.Space)]
    [InlineData(HostKey.Plus, UiKey.ZoomIn)]
    public void Letters_are_shortcuts_only_while_no_name_is_typed(HostKey key, UiKey expected)
    {
        Assert.Equal(expected, KeyboardInput.Map(key, typing: false));
        Assert.Null(KeyboardInput.Map(key, typing: true));
    }

    [Theory]
    [InlineData(HostKey.Backspace, UiKey.Backspace)]
    [InlineData(HostKey.Enter, UiKey.Enter)]
    [InlineData(HostKey.Left, UiKey.Left)]
    public void Editing_keys_work_while_typing(HostKey key, UiKey expected)
    {
        Assert.Equal(expected, KeyboardInput.Map(key, typing: true));
    }

    [Fact]
    public void Options_are_read_from_the_command_line()
    {
        var options = StartOptions.Parse(["--", "--install=/x", "--scale=3", "--nointro"]);

        Assert.Equal(new StartOptions("/x", null, 3, true, null), options);
        Assert.True(StartOptions.Parse(["--fullscreen"]).Fullscreen);
        Assert.False(StartOptions.Parse(["--window"]).Fullscreen);

        var setup = StartOptions.Parse(["--import=/d/holiday.cue", "--import-only"]);
        Assert.Equal("/d/holiday.cue", setup.Import);
        Assert.True(setup.ImportOnly);
        Assert.False(StartOptions.Parse(["--import=/d/holiday.cue"]).ImportOnly);
    }

    [Fact]
    public void Installation_is_taken_from_option_variable_or_a_parent_folder()
    {
        var program = Path.Combine(_root, "src", "App", "bin");
        var data = Path.Combine(_root, "data", "cd");
        Directory.CreateDirectory(program);
        Directory.CreateDirectory(data);

        Assert.Equal("a", AppPaths.FindInstallation("a", "b", program, _root));
        Assert.Equal("b", AppPaths.FindInstallation(null, "b", program, _root));
        Assert.Equal(data, AppPaths.FindInstallation(null, null, program + Path.DirectorySeparatorChar, "/"));

        var extended = Path.Combine(_root, "data", "cd-ext");
        Directory.CreateDirectory(extended);
        Assert.Equal(extended, AppPaths.FindInstallation(null, null, program, "/"));
    }

    [Fact]
    public void Old_saves_are_imported_once_and_stay_where_they_were()
    {
        var old = Path.Combine(_root, "old");
        var target = Path.Combine(_root, "new", "saves");
        Directory.CreateDirectory(old);
        File.WriteAllText(Path.Combine(old, "a.ohsave"), "game");
        File.WriteAllText(Path.Combine(old, "settings.json"), "{}");
        File.WriteAllText(Path.Combine(old, "other.log"), "x");

        Assert.True(AppPaths.ImportSaves(old, target));
        File.Delete(Path.Combine(target, "a.ohsave"));
        Assert.False(AppPaths.ImportSaves(old, target));

        Assert.Equal(["settings.json"], Directory.GetFiles(target).Select(Path.GetFileName));
        Assert.True(File.Exists(Path.Combine(old, "a.ohsave")));
    }
}
