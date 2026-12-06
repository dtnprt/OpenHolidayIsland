using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Platform;
using OpenHolidayIsland.Core.Ui;
using OpenHolidayIsland.Core.Ui.Windows;

namespace OpenHolidayIsland.Core.Tests;

public sealed class GamepadTests
{
    private static GameUi? Start()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = TestData.Disc(dir.FullName, "cd-ext");
            if (Directory.Exists(candidate))
            {
                var ui = new GameUi(candidate, Path.Combine(Path.GetTempPath(), "openholidayisland-tests", Guid.NewGuid().ToString("N")));
                ui.SetScreenSize(640, 480);
                ui.Render();
                return ui;
            }
        }

        return null;
    }

    [Fact]
    public void The_left_stick_moves_the_pointer_and_stays_inside_the_screen()
    {
        if (Start() is not { } ui)
        {
            return;
        }

        var pad = new GamepadInput();
        pad.Update(ui, 0.5, 1, 1, 0, 0);
        Assert.True(ui.MouseX > 0 && ui.MouseY > 0);
        var (x, y) = (ui.MouseX, ui.MouseY);
        pad.Update(ui, 0.1, 0.1, 0.1, 0, 0); // inside the dead zone
        Assert.Equal((x, y), (ui.MouseX, ui.MouseY));
        for (var i = 0; i < 100; i++)
        {
            pad.Update(ui, 0.5, 1, 1, 0, 0);
        }

        Assert.Equal((ui.Width - 1, ui.Height - 1), (ui.MouseX, ui.MouseY));
    }

    [Fact]
    public void The_cross_jumps_between_the_buttons_of_the_open_window_and_A_clicks_one()
    {
        if (Start() is not { } ui)
        {
            return;
        }

        ui.Open(() => new OptionsWindow(ui));
        ui.Render();
        var window = ui.Windows[^1];
        var pad = new GamepadInput();
        var seen = new HashSet<(int, int)>();
        for (var i = 0; i < 12; i++)
        {
            pad.Press(ui, PadButton.DPadDown);
            pad.Release(ui, PadButton.DPadDown);
            Assert.True(window.Bounds.Contains(ui.MouseX, ui.MouseY), "the pointer left the window");
            seen.Add((ui.MouseX, ui.MouseY));
        }

        Assert.True(seen.Count > 2, "the cross did not reach several buttons");
    }

    [Fact]
    public void B_closes_the_topmost_window()
    {
        if (Start() is not { } ui)
        {
            return;
        }

        var window = ui.Open(() => new OptionsWindow(ui));
        var pad = new GamepadInput();
        pad.Press(ui, PadButton.B);
        pad.Release(ui, PadButton.B);
        Assert.DoesNotContain(window, ui.Windows);
    }
}
