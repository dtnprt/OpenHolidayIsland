using OpenHolidayIsland.Core.Ui;

namespace OpenHolidayIsland.Core.Tests;

public sealed class UiSettingsTests
{
    [Fact]
    public void Old_settings_with_the_former_default_get_the_one_bar_at_the_top()
    {
        var old = new UiSettings { Toolbar = ToolbarSide.Bottom, Revision = 0 };
        old.Upgrade();
        Assert.Equal(ToolbarSide.Top, old.Toolbar);
        Assert.Equal(UiSettings.CurrentRevision, old.Revision);

        var chosen = new UiSettings { Toolbar = ToolbarSide.Bottom }; // chosen after the change: stays
        chosen.Upgrade();
        Assert.Equal(ToolbarSide.Bottom, chosen.Toolbar);

        var side = new UiSettings { Toolbar = ToolbarSide.Left, Revision = 0 };
        side.Upgrade();
        Assert.Equal(ToolbarSide.Left, side.Toolbar);
    }
}
