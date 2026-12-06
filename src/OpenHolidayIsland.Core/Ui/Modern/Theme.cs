namespace OpenHolidayIsland.Core.Ui.Modern;

/// <summary>Colours and measures of the modern interface.</summary>
internal static class Theme
{
    public const int Radius = 10;
    public const int SmallRadius = 6;
    public const int HeaderHeight = 34;

    public static readonly UiColor Panel = new(18, 28, 40);
    public static readonly UiColor White = new(255, 255, 255);
    public static readonly UiColor Text = new(236, 242, 247);
    public static readonly UiColor Muted = new(171, 190, 207);
    public static readonly UiColor Face = new(188, 199, 210);
    public static readonly UiColor Accent = new(38, 166, 184);
    public static readonly UiColor Good = new(104, 214, 134);
    public static readonly UiColor Warn = new(250, 189, 77);
    public static readonly UiColor Bad = new(255, 112, 99);

    /// <summary>Colour of a percentage where more is better.</summary>
    public static UiColor Level(int percent) => percent >= 60 ? Good : percent >= 30 ? Warn : Bad;
}
