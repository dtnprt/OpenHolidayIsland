namespace OpenHolidayIsland.Core.Ui;

/// <summary>"Gebäudeumrandung" in the options window.</summary>
public enum BorderMode
{
    Owner,
    Utilisation,
    None,
}

/// <summary>How the modern interface enlarges the films (not in the original).</summary>
public enum FilmFilter
{
    Lines,
    Smooth,
    Pixels,
}

/// <summary>The screen edge of the tool buttons in the modern interface.</summary>
public enum ToolbarSide
{
    Bottom,
    Top,
    Left,
    Right,
}

/// <summary>How often the running game is saved by itself (not in the original).</summary>
public enum AutoSaveInterval
{
    Off,
    Month,
    Quarter,
    Year,
}

/// <summary>Settings of the OPTIONEN window.</summary>
public sealed class UiSettings
{
    public bool Music { get; set; } = true;

    public int MusicTrack { get; set; } = 1;

    /// <summary>Tracks left out of the sequence, one bit each (the original's DS:6EF2..6EF8); the chosen one always plays.</summary>
    public int TracksOff { get; set; }

    public bool TrackOn(int track) => track == MusicTrack || (TracksOff & (1 << track)) == 0;

    /// <summary>Puts a track into the sequence or takes it out; the chosen track stays in (seg13:01FA).</summary>
    public void ToggleTrack(int track)
    {
        if (track != MusicTrack)
        {
            TracksOff ^= 1 << track;
        }
    }

    public double MusicVolume { get; set; } = 0.35;

    public bool Sounds { get; set; } = true;

    public double SoundVolume { get; set; } = 0.35;

    public bool Speech { get; set; } = true;

    public double SpeechVolume { get; set; } = 0.35;

    /// <summary>Slider position 0..1.</summary>
    public double GameSpeed { get; set; } = 0.5;

    public bool NewsAuctions { get; set; } = true;

    public bool NewsBuildings { get; set; } = true;

    public bool NewsSabotage { get; set; } = true;

    public bool NewsCongratulations { get; set; } = true;

    public BorderMode Border { get; set; } = BorderMode.Utilisation;

    public bool YearBalance { get; set; } = true;

    public bool AuctionWaits { get; set; } = true;

    /// <summary>Ask the release page once at the start whether a newer version exists (nothing is sent).</summary>
    public bool CheckUpdates { get; set; } = true;

    /// <summary>Saves are synchronised by themselves (at the start, after saving, at the end), once the device is paired.</summary>
    public bool SyncAutomatic { get; set; } = true;

    /// <summary>The address of the Campsite server last entered for pairing.</summary>
    public string SyncServer { get; set; } = string.Empty;

    public bool UpdatePrereleases { get; set; }

    public bool ButtonHelp { get; set; } = true;

    public bool Animations { get; set; } = true;

    public bool Catastrophes { get; set; }

    /// <summary>The modern interface (not in the original); off shows the original screen.</summary>
    public bool Modern { get; set; } = true;

    /// <summary>Where the modern tool buttons sit; the build menu opens next to them.</summary>
    public ToolbarSide Toolbar { get; set; } = ToolbarSide.Top;

    /// <summary>The newest <see cref="Revision"/>; settings made from scratch have it.</summary>
    public const int CurrentRevision = 1;

    /// <summary>
    /// Which changes of the defaults the stored settings have been brought up to; a file written before there was one
    /// counts as 0.
    /// </summary>
    public int Revision { get; set; } = CurrentRevision;

    /// <summary>Brings settings read from a file up to the current defaults where the player had not chosen.</summary>
    public void Upgrade()
    {
        if (Revision < 1 && Toolbar == ToolbarSide.Bottom)
        {
            Toolbar = ToolbarSide.Top; // bottom was the default until figures, tools and clock shared one bar at the top
        }

        Revision = CurrentRevision;
    }

    /// <summary>The modern interface shows a small overview map next to the zoom buttons (N).</summary>
    public bool Minimap { get; set; } = true;

    /// <summary>The modern interface shows the switch of the colour layers; off it is folded to a pin.</summary>
    public bool LayerBar { get; set; } = true;

    /// <summary>The wheel zooms the map and Ctrl + wheel scrolls it, instead of the other way round.</summary>
    public bool WheelZooms { get; set; }

    /// <summary>How long the pointer has to rest on land before the modern interface tells about it.</summary>
    public double TooltipSeconds { get; set; } = 0.7;

    /// <summary>Window height per step of the automatic interface size.</summary>
    public int LinesPerSizeStep { get; set; } = 900;

    public double FilmLineDepth { get; set; } = 0.4;

    /// <summary>Makes up for the light the dark gaps between the lines take.</summary>
    public double FilmLineBrightness { get; set; } = 1.18;

    /// <summary>Scan lines need this many pixels per line of the film to be seen as lines.</summary>
    public double FilmLinePixels { get; set; } = 2.5;

    public int TouchpadPixels { get; set; } = 24;

    /// <summary>The modern interface counts in Holiday-Credits instead of DM (not in the original).</summary>
    public bool Credits { get; set; } = true;

    /// <summary>
    /// The SoundFont bank of the music: <see cref="Media.SoundFonts.Automatic"/>, a file, or empty for the own
    /// synthesizer.
    /// </summary>
    public string SoundFont { get; set; } = Media.SoundFonts.Automatic;

    /// <summary>The game covers the whole screen (F11, Alt+Enter).</summary>
    public bool Fullscreen { get; set; }

    /// <summary>Besides the periodic saves, the game is then also saved when it is left.</summary>
    public AutoSaveInterval AutoSave { get; set; } = AutoSaveInterval.Month;

    /// <summary>How many periodic saves are kept.</summary>
    public int AutoSaveKeep { get; set; } = 3;

    public FilmFilter Films { get; set; } = FilmFilter.Lines;

    /// <summary>Window pixels per unit of the game screen as chosen by the player; 0 is automatic.</summary>
    public double UiScale { get; set; }

    public const double LeastWindowOpacity = 0.65;

    private double _windowOpacity = 0.85;

    /// <summary>How opaque panels and window backgrounds of the modern interface are, 0.65..1.</summary>
    public double WindowOpacity
    {
        get => _windowOpacity;
        set => _windowOpacity = Math.Clamp(value, LeastWindowOpacity, 1);
    }

    public double DaysPerSecond => 0.4 * Math.Pow(50, Math.Clamp(GameSpeed, 0, 1));
}
