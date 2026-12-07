using System.Globalization;
using System.Text.Json;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Media;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Sync;
using OpenHolidayIsland.Core.Ui.Modern;
using OpenHolidayIsland.Core.World;
using OpenHolidayIsland.Core.Ui.Windows;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// The whole game screen in the look of the original: skin windows, input handling and the game loop.
/// It renders into a software framebuffer; a frontend only has to show <see cref="Render"/>, forward
/// input and play the requested sounds.
/// </summary>
public sealed partial class GameUi
{
    private const double RepeatDelay = 0.4;
    private const double RepeatInterval = 0.08;

    private readonly string _installPath;
    private readonly List<UiWindow> _windows = [];
    private readonly Dictionary<Type, UiWindow> _instances = [];
    private readonly HashSet<UiKey> _heldKeys = [];
    private RgbaImage _frame = new(640, 480);
    private (UiWindow Window, UiRegion Region)? _pressed;
    private (int X, int Y)? _grab;
    private double _repeatTimer;
    private double _dayAccumulator;
    private double _messageTimer;
    private bool _rightDrag;
    private bool _rightMoved;
    private bool _paintedModern = true;
    private ToolbarSide _paintedToolbar;

    public GameUi(string installPath, string saveDirectory, ISaveSyncBackend? syncBackend = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(saveDirectory);
        _installPath = installPath;
        SaveDirectory = saveDirectory;
        Installation = GameDataInstallation.Open(installPath);
        Assets = new UiAssets(Installation);
        Font = LegacyFont.Load(Assets);
        PlayerName = Assets.Text("NAMEN.TXT", 1, PlayerName); // Spieler1, in English Player1
        UiText.UseEnglish(
            Assets.TextAfter("SONSTIGE.TXT", "_TXTLaden_", 1, "Laden") == "Load",
            Assets.TextAfter("HAUPTSCH.TXT", "TextWaehrung=", 1, "DM"));
        Settings = LoadSettings();
        StartSync(syncBackend);
        ShowStartScreen();
    }

    public event Action<string>? SoundRequested;

    public event Action? QuitRequested;

    /// <summary>The sound track of a film that starts now, or null to stop it.</summary>
    public event Action<PcmAudio?>? MovieAudioRequested;

    public GameDataInstallation Installation { get; }

    public UiAssets Assets { get; }

    public LegacyFont Font { get; }

    public UiSettings Settings { get; }

    private readonly List<Notice> _notices = [];

    /// <summary>News shown as small notices on the map (comfort mode), oldest first.</summary>
    public IReadOnlyList<Notice> Notices => _notices;

    private string SettingsFile => Path.Combine(SaveDirectory, "settings.json");

    public string SaveDirectory { get; }

    public GameState? State { get; private set; }

    public IsoMapRenderer? Renderer { get; private set; }

    public MainWindow? Main { get; private set; }

    public string PlayerName { get; set; } = "Spieler1";

    /// <summary>Player colour 0..7 (yellow, orange, pink, purple, rose, cyan, blue, green).</summary>
    public int PlayerColor { get; set; }

    public bool Paused { get; private set; }

    public int Width { get; private set; } = 640;

    public int Height { get; private set; } = 480;

    public int MouseX { get; private set; }

    /// <summary>
    /// Played with fingers (not original): no hover help, and the host makes everything as large as fits.
    /// </summary>
    public bool TouchMode { get; set; }

    public int MouseY { get; private set; }

    public bool Dirty { get; private set; } = true;

    private double _pixelScale = 1;

    /// <summary>
    /// Display pixels per unit of the game screen, set by the frontend. The modern interface renders its frame in
    /// this resolution; the original one stays at one pixel per unit and is enlarged by the frontend.
    /// </summary>
    public double PixelScale
    {
        get => _pixelScale;
        set
        {
            _pixelScale = Math.Clamp(value, 1, 6);
            Invalidate();
        }
    }

    private IReadOnlyList<string>? _soundFonts;

    /// <summary>The SoundFont banks found (searched on first use and when the options are opened).</summary>
    public IReadOnlyList<string> SoundFontFiles => _soundFonts ??= SoundFonts.Find(SoundFonts.Folders(SaveDirectory));

    /// <summary>The bank the music is played with, null for the own synthesizer.</summary>
    public string? SoundFontFile => SoundFonts.Resolve(Settings.SoundFont, SoundFontFiles);

    public void SearchSoundFonts() => _soundFonts = null;

    /// <summary>The sizes the player can choose from, set by the frontend (see <see cref="UiSettings.UiScale"/>).</summary>
    public IReadOnlyList<double> ScaleChoices { get; set; } = [];

    private double _mapEnlargement = 1;

    /// <summary>
    /// The map zoom that counts as 100 %, set by the frontend: with smaller windows and buttons the map keeps its
    /// size on the display.
    /// </summary>
    public double MapEnlargement
    {
        get => _mapEnlargement;
        set
        {
            value = Math.Clamp(value, MainWindow.ZoomLevels[0], MainWindow.ZoomLevels[^1]);
            var change = value / _mapEnlargement;
            _mapEnlargement = value;
            if (change != 1)
            {
                Main?.Rescale(change);
            }
        }
    }

    /// <summary>Short message shown in the grey panel at the lower left of the main window.</summary>
    public string Message { get; private set; } = string.Empty;

    /// <summary>News of the running game, newest first.</summary>
    public List<NewsItem> News { get; } = [];

    private readonly Queue<NewsItem> _unseen = new();

    /// <summary>Open windows, back to front.</summary>
    public IReadOnlyList<UiWindow> Windows => _windows;

    public string MusicFile => !Settings.Music || State is null
        ? string.Empty
        : _endMusic.Length > 0
            ? _endMusic
            : MusicTracks[Math.Clamp(Settings.MusicTrack, 0, MusicTracks.Count - 1)].File;

    private IReadOnlyList<(string Title, string File)>? _musicTracks;

    /// <summary>
    /// The tunes of the options: the seven MIDI files of the original, then the audio tracks of the extended disc if they
    /// were set up from its image (not original: there a separate program, AUDIOCD.EXE, plays them). A MIDI file is named
    /// as in <c>MUSIK</c>, an audio track by its path from the data folder.
    /// </summary>
    public IReadOnlyList<(string Title, string File)> MusicTracks => _musicTracks ??= FindMusicTracks();

    private List<(string Title, string File)> FindMusicTracks()
    {
        var tracks = OptionsWindow.Tracks.ToList();
        var folder = Installation.RootPrefix + Data.DiscImport.AudioFolder;
        if (Installation.Files.DirectoryExists(folder))
        {
            var audio = Installation.Files.EnumerateFiles(folder, ".WAV").Order(StringComparer.OrdinalIgnoreCase).ToList();
            for (var i = 0; i < audio.Count; i++)
            {
                tracks.Add(($"CD-Track {i + 1}", audio[i][Installation.RootPrefix.Length..]));
            }
        }

        return tracks;
    }

    /// <summary>
    /// The tune of the end of the game plays once (the original turns its sequence of tracks off for the final
    /// form and does not repeat the tune); the music of the game loops.
    /// </summary>
    public bool MusicOnce => _endMusic.Length > 0 && _endMusic != EndLoopMusic;

    /// <summary>
    /// The host's tune has ended: after the tune of the end of the game ENDELOOP.MID follows and repeats (the timer of
    /// the Schluss form, 1068:18BF); during the game the next track of the sequence.
    /// </summary>
    public void MusicFinished()
    {
        if (MusicOnce)
        {
            _endMusic = EndLoopMusic;
        }
        else if (_endMusic.Length == 0)
        {
            NextTrack();
        }
    }

    /// <summary>A tune has ended: the next track of the sequence follows; without another one it starts again (seg4:36AE).</summary>
    public void NextTrack()
    {
        var count = MusicTracks.Count;
        var start = Math.Clamp(Settings.MusicTrack, 0, count - 1);
        for (var step = 1; step < count; step++)
        {
            var track = (start + step) % count;
            if (Settings.TrackOn(track))
            {
                Settings.MusicTrack = track;
                return;
            }
        }
    }

    public void Invalidate() => Dirty = true;

    public void PlaySound(string name)
    {
        if (Settings.Sounds)
        {
            SoundRequested?.Invoke(name);
        }
    }

    /// <summary>A spoken line (folder SPRADEU1 of the disc, SPRACHE1 in English, such as the auctioneer's calls).</summary>
    public void PlaySpeech(string name)
    {
        if (Settings.Speech)
        {
            SoundRequested?.Invoke($"{SpeechFolder}1/{name}");
        }
    }

    /// <summary>
    /// The speech folders without their number 1-3: SPRADEU in the German version, SPRACHE in the English one
    /// (the same file names).
    /// </summary>
    public string SpeechFolder => _speechFolder ??=
        Installation.Files.DirectoryExists(Installation.RootPrefix + "SPRACHE1") ? "SPRACHE" : "SPRADEU";

    private string? _speechFolder;

    /// <summary>
    /// Speaks a news item: SOUNNAME.DAT names the line of its group (or "kein"), the folder SPRADEU1-3 follows
    /// the item's variant (1048:0e10: field +0x10 mod 3). Returns the seconds it lasts, 0 if nothing is said.
    /// </summary>
    public double SpeakNews(NewsItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var line = Assets.DataLine("SOUNNAME.DAT", item.Group).Trim();
        if (!Settings.Speech || !line.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var name = $"{SpeechFolder}{(item.Variant % 3) + 1}/{line[..^4]}";
        var seconds = SoundSeconds(name);
        if (seconds > 0)
        {
            SoundRequested?.Invoke(name);
        }

        return seconds;
    }

    /// <summary>The length of a sound (a name as for <see cref="SoundRequested"/>), 0 if there is none.</summary>
    public double SoundSeconds(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (_soundSeconds.TryGetValue(name, out var known))
        {
            return known;
        }

        var path = Installation.RootPrefix + (name.Contains('/', StringComparison.Ordinal) ? name : "SOUND/" + name) + ".WAV";
        var seconds = 0.0;
        try
        {
            using var stream = Installation.Files.OpenRead(path);
            var wave = PcmAudio.ReadWave(stream);
            seconds = (double)wave.Samples.Length / Math.Max(1, wave.Channels) / Math.Max(1, wave.SampleRate);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
        }

        _soundSeconds[name] = seconds;
        return seconds;
    }

    private readonly Dictionary<string, double> _soundSeconds = new(StringComparer.OrdinalIgnoreCase);

    public void ShowMessage(string text)
    {
        Message = text;
        _messageTimer = 5;
        Invalidate();
    }

    /// <summary>Settings are kept next to the save games.</summary>
    private UiSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var text = File.ReadAllText(SettingsFile);
                var loaded = JsonSerializer.Deserialize<UiSettings>(text) ?? new UiSettings();
                using (var document = JsonDocument.Parse(text))
                {
                    if (document.RootElement.ValueKind == JsonValueKind.Object && !document.RootElement.TryGetProperty(nameof(UiSettings.Revision), out _))
                    {
                        loaded.Revision = 0; // written before the revisions
                    }
                }

                loaded.Upgrade();
                return loaded;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Message = $"Einstellungen nicht lesbar: {ex.Message}";
        }

        return new UiSettings();
    }

    /// <summary>Switches between window and full screen; the frontend follows the setting.</summary>
    public void ToggleFullscreen()
    {
        Settings.Fullscreen = !Settings.Fullscreen;
        SaveSettings();
        Invalidate();
    }

    public void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(SaveDirectory);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(Settings));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage($"Einstellungen nicht gespeichert: {ex.Message}");
        }
    }

    /// <summary>Sets the game speed (a negative value pauses) without the big pause picture.</summary>
    public void SetSpeed(double speed)
    {
        if (_instances.TryGetValue(typeof(PauseWindow), out var window))
        {
            _windows.Remove(window);
        }

        Paused = speed < 0;
        if (speed >= 0)
        {
            Settings.GameSpeed = speed;
        }

        Invalidate();
    }

    public void OpenNotice(NewsItem item)
    {
        DismissNotice(item);
        Open(() => new NewsWindow(this)).Show(item);
    }

    public void DismissNotice(NewsItem item)
    {
        _notices.RemoveAll(n => n.Item == item);
        Invalidate();
    }

    public string ErrorText(BuildResult result, bool water = false)
    {
        var number = result switch
        {
            BuildResult.Ok => 0,
            BuildResult.OutOfMap => 22,
            BuildResult.BadGround => water ? 11 : 21,
            BuildResult.NotFlat => 20,
            BuildResult.Occupied => 1,
            BuildResult.RoadInTheWay => 2,
            BuildResult.NotYours => 23,
            BuildResult.NotEnoughMoney => 9,
            _ => 24,
        };
        return number == 0
            ? string.Empty
            : Assets.Text("FEHLER.TXT", number - 1, "Geht nicht!").TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
    }

    /// <summary>Why a sabotage cannot be tried (FEHLER.TXT).</summary>
    public string SabotageText(SabotageResult result)
    {
        var (line, fallback) = result switch
        {
            SabotageResult.OutOfMap => (22, "Außerhalb der Karte."),
            SabotageResult.OwnProperty => (25, "Das gehört Ihnen selbst."),
            SabotageResult.NotEnoughMoney => (14, "Nicht genug Geld."),
            _ => (26, "Hier nicht anwendbar."),
        };
        return Assets.Text("FEHLER.TXT", line - 1, fallback).TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
    }

    public void ShowError(BuildResult result, bool water = false)
    {
        if (result == BuildResult.Ok)
        {
            return;
        }

        ShowMessage(ErrorText(result, water));
        PlaySound("BUTTLO8B");
    }

    public void SetPaused(bool paused)
    {
        Paused = paused;
        if (paused)
        {
            Open<PauseWindow>(() => new PauseWindow(this));
        }
        else if (_instances.TryGetValue(typeof(PauseWindow), out var window))
        {
            _windows.Remove(window);
        }

        Invalidate();
    }

    public void Quit()
    {
        AutoSaveOnLeaving();
        SaveSettings();
        Sync.Finish(TimeSpan.FromSeconds(8)); // a run started by the auto-save above
        QuitRequested?.Invoke();
    }

    public void PlayMovieAudio(PcmAudio? audio) => MovieAudioRequested?.Invoke(Settings.Sounds ? audio : null);

    /// <summary>Shows the opening film over the start dialog.</summary>
    public void PlayIntro() => PlayFilm("Titel.avi");

    /// <summary>
    /// "Beenden" of the Schluss form: the film ABEnde.avi, then the program ends (1068:0E68 starts the film, 1068:17AD
    /// tidies up and halts when it is over).
    /// </summary>
    public void QuitWithFilm()
    {
        foreach (var window in _windows.OfType<Windows.FinalWindow>().ToList())
        {
            Close(window);
        }

        var film = Open(() => new MovieWindow(this));
        if (film.Play(EndFilm))
        {
            film.Ended = Quit;
            return;
        }

        Close(film);
        Quit();
    }

    private void PlayFilm(string name)
    {
        var window = Open(() => new MovieWindow(this));
        if (!window.Play(name))
        {
            Close(window);
        }
    }

    public string NewsText(NewsItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Localize(Assets.Text("NACHRICH.TXT", 1 + (3 * item.Group) + item.Variant).TrimEnd('*', ' '));
    }

    private void Published(NewsItem item)
    {
        News.Insert(0, item);
        var wanted = item.Kind switch
        {
            EventKind.Auction => Settings.NewsAuctions,
            EventKind.NewBuilding => Settings.NewsBuildings,
            EventKind.Congratulation => Settings.NewsCongratulations,
            EventKind.Sabotage => Settings.NewsSabotage,
            _ => true,
        };
        if (!wanted)
        {
            return;
        }

        if (Settings.Modern && item.Offer == NewsOffer.None)
        {
            _notices.Add(new Notice(item, 12));
            if (_notices.Count > 3)
            {
                _notices.RemoveAt(0);
            }

            PlaySound("NEWSKURZ");
        }
        else
        {
            _unseen.Enqueue(item);
        }
    }

    // ------------------------------------------------------------------ screens

    public void ShowStartScreen()
    {
        AutoSaveOnLeaving();
        ResetWindows();
        State = null;
        Renderer = null;
        Main = null;
        _windows.Add(new BackdropWindow(this));
        Open<StartWindow>(() => new StartWindow(this));
    }

    public void StartScenario(string scenarioPath, Difficulty difficulty = Difficulty.Easy)
    {
        var (session, tables, rules) = LoadSession(scenarioPath);
        Begin(new GameState(session, rules, difficulty: difficulty), tables);
        // The original shows the goal only in the start window and goes straight into the game (seen in the XP VM);
        // the modern interface repeats it once the map is there.
        var goal = State!.Goal;
        if (Settings.Modern && goal.Description.Length > 0)
        {
            Open<MessageWindow>(() => new MessageWindow(this)).Show(goal.Title, goal.Description);
        }
    }

    /// <summary>A standard game on a freshly generated island (the tutorial map provides the file frame).</summary>
    public void StartIsland(IslandOptions options, Difficulty difficulty = Difficulty.Easy, int opponents = 0)
    {
        var (session, tables, rules) = LoadSession(Installation.RootPrefix + "MAPS/TUTORIAL.MAP");
        IslandGenerator.Generate(session.RuntimeGrids, options);
        IslandGenerator.GenerateLocation(session.RuntimeGrids, session.Location, options.Seed);
        Begin(new GameState(session, rules, options.Seed, ScenarioGoal.Standard, difficulty, opponents), tables);
    }

    /// <summary>The name of an owner from the scenario's name table.</summary>
    internal string OwnerName(int owner)
    {
        if (owner == GameState.PlayerOwner)
        {
            return PlayerName;
        }

        var names = State?.Session.Scenario.NameTables[0];
        var name = names is not null && owner >= 2 && owner <= names.Count ? names[owner - 1].Trim() : string.Empty;
        return name.Length > 0 ? name : owner >= 2 ? $"Gegner {owner - 1}" : "niemand";
    }

    // SCHLUSS.TXT: the headlines in lines 3 (won) and 4 (lost), then from line 6 on a sentence of success for the
    // standard game, the tutorial and every scenario, followed by the sentences of failure in the same order. The
    // expansion's file knows six scenarios more.
    public string GoalMessage(ScenarioGoal goal, bool won)
    {
        ArgumentNullException.ThrowIfNull(goal);
        const int First = 5;
        var number = goal.Scenario?.Number ?? 0;
        var entry = number is 0 ? 0 : number <= 6 ? number + 1 : number;
        var entries = Assets.Text("SCHLUSS.TXT", First + 27).Length > 0 ? 14 : 8;
        var headline = won
            ? Assets.Text("SCHLUSS.TXT", 2, "Glückwunsch! Sie haben das Ziel erreicht.")
            : Assets.Text("SCHLUSS.TXT", 3, "Sie haben das Ziel nicht erreicht.");
        var reason = entry < entries ? Assets.Text("SCHLUSS.TXT", First + (won ? 0 : entries) + entry) : string.Empty;
        return $"{headline} {reason}".Trim();
    }

    public void LoadGame(string file)
    {
        if (IsOriginalSave(file))
        {
            var relative = Path.GetRelativePath(Installation.Files.RootPath, file).Replace('\\', '/');
            var (original, originalTables, originalRules) = LoadSession(relative);
            Begin(new GameState(original, originalRules, resume: true), originalTables);
            ShowMessage("Spielstand des Originals geladen.");
            return;
        }

        SaveData data;
        using (var stream = File.OpenRead(file))
        {
            data = SaveData.Read(stream);
        }

        var (session, tables, rules) = LoadSession(data.Scenario);
        Begin(GameState.Load(session, rules, data), tables);
        ShowMessage("Spielstand geladen.");
    }

    /// <summary>Writes the running game into the save directory and returns the file name.</summary>
    public string SaveGame(string name)
    {
        if (State is null)
        {
            throw new InvalidOperationException("No running game.");
        }

        Directory.CreateDirectory(GamesDirectory);
        var path = Path.Combine(GamesDirectory, name + ".ohsave");
        var preview = SavePreview();
        var state = State;
        WriteSafely(path, stream => state.Save(stream, preview));
        _summaries.Remove(path);
        SyncNow(automatic: true);
        ShowMessage($"Gespeichert: {name}");
        return path;
    }

    /// <summary>Our saves and the original's (its <c>MAPS</c> folder without the tutorial), newest first, as full paths.</summary>
    public IReadOnlyList<string> SaveFiles()
    {
        var files = Directory.Exists(GamesDirectory) ? Directory.GetFiles(GamesDirectory, "*.ohsave").ToList() : [];
        var maps = Installation.RootPrefix + "MAPS";
        if (Installation.Files.DirectoryExists(maps))
        {
            files.AddRange(Installation.Files.EnumerateFiles(maps, ".MAP")
                .Where(f => !Path.GetFileName(f).Equals("TUTORIAL.MAP", StringComparison.OrdinalIgnoreCase))
                .Select(f => Path.Combine(Installation.Files.RootPath, f)));
        }

        return files.OrderByDescending(File.GetLastWriteTimeUtc).ToList();
    }

    /// <summary>A game saved by the original (a <c>.MAP</c> of its <c>MAPS</c> folder); it is never deleted here.</summary>
    public static bool IsOriginalSave(string file) =>
        Path.GetExtension(file).Equals(".MAP", StringComparison.OrdinalIgnoreCase);

    internal (GameSession Session, GraphicsTables Tables, GameRules Rules) LoadSession(string scenarioPath)
    {
        var session = GameSession.Start(_installPath, scenarioPath);
        var tables = GraphicsTables.Load(session.Installation);
        return (session, tables, GameRules.Load(session.Installation, tables, session.BuildingCatalog));
    }

    private void Begin(GameState state, GraphicsTables tables)
    {
        ResetWindows();
        ClearUndo();
        _endMusic = string.Empty;
        End = null;
        State = state;
        Renderer = new IsoMapRenderer(state.Session, tables, new AtlasLibrary(state.Session.Installation)) { Figures = state.Figures, Rotation = state.View };
        if (!state.StartedFromFile && state.Date.Year < 1996)
        {
            state.AdvanceDay(); // a new random island opens on 1 January with the first settlement done
        }

        Main = new MainWindow(this, state, Renderer);
        _windows.Add(Main);
        Paused = false;
        News.Clear();
        _unseen.Clear();
        _notices.Clear();
        state.NewsPublished += Published;
        state.MapChanged += Invalidate;
        state.FigureSound += PlaySound;
        state.Spent += (row, col, amount) => Main?.AddPopup(row, col, Money(amount));
        state.ConstructionFinished += building =>
        {
            if (Settings.NewsBuildings)
            {
                ShowMessage($"{building.Name} fertig.");
                PlaySound("HAMMER");
            }
        };
        Invalidate();
    }

    private void ResetWindows()
    {
        _shown.Clear();
        _fadingIn.Clear();
        _fadingOut.Clear();
        _windows.Clear();
        _instances.Clear();
        _pressed = null;
        _grab = null;
        _dayAccumulator = 0;
        Message = string.Empty;
    }

    // ------------------------------------------------------------------ windows

    /// <summary>The instance of a window type if it is open.</summary>
    public T? Find<T>()
        where T : UiWindow => IsOpen<T>() ? (T)_instances[typeof(T)] : null;

    public bool IsOpen<T>()
        where T : UiWindow => _instances.TryGetValue(typeof(T), out var w) && _windows.Contains(w);

    public T Open<T>(Func<T> factory)
        where T : UiWindow
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (!_instances.TryGetValue(typeof(T), out var window))
        {
            window = factory();
            _instances[typeof(T)] = window;
        }

        if (!window.Placed)
        {
            Place(window);
            window.Placed = true;
        }

        _windows.Remove(window);
        _windows.Add(window);
        Invalidate();
        return (T)window;
    }

    public void Toggle<T>(Func<T> factory)
        where T : UiWindow
    {
        if (IsOpen<T>())
        {
            Close(_instances[typeof(T)]);
        }
        else
        {
            Open(factory);
        }
    }

    public void Close(UiWindow window)
    {
        if (_windows.Contains(window))
        {
            FadeOut(window);
        }

        _windows.Remove(window);
        if (window is OptionsWindow)
        {
            SaveSettings();
        }

        if (window is PauseWindow)
        {
            Paused = false;
        }

        Invalidate();
    }

    internal void Place(UiWindow window)
    {
        var (x, y) = Settings.Modern ? PlaceModern(window) : window switch
        {
            FinanceWindow => (Width - window.Width - 8, 64),
            OverviewWindow => (Width - window.Width - 8, Height - window.Height - 8),
            CompassWindow => (Width - window.Width, 0),
            BuildingsWindow => (8, Height - window.Height - 24),
            BuildWindow => (8, Height - window.Height - 24),
            _ => ((Width - window.Width) / 2, (Height - window.Height) / 2),
        };
        window.X = Math.Clamp(x, 0, Math.Max(0, Width - window.Width));
        window.Y = Math.Clamp(y, 0, Math.Max(0, Height - window.Height));
    }

    private (int X, int Y) PlaceModern(UiWindow window)
    {
        var centre = (X: (Width - window.Width) / 2, Y: (Height - window.Height) / 2);
        var free = MainWindow.FreeArea(this);
        var right = free.Right - window.Width - 10;
        var low = free.Bottom - window.Height;
        var high = Math.Min(free.Y, low);
        if (TouchMode && window is InfoWindow or BuildWindow)
        {
            return (centre.X, low); // a sheet at the bottom, the map stays in sight above it
        }

        return window switch
        {
            FinanceWindow or InfoWindow => (right, high),
            OverviewWindow => (right, low),
            BuildingsWindow => (free.X + 10, high),
            BuildWindow => Settings.Toolbar switch
            {
                ToolbarSide.Top => (centre.X, free.Y),
                ToolbarSide.Left => (free.X + 4, free.Y),
                ToolbarSide.Right => (right - MainWindow.ZoomSpace, free.Y),
                _ => (centre.X, low),
            },
            _ => centre,
        };
    }

    // ------------------------------------------------------------------ input

    public void SetScreenSize(int width, int height)
    {
        width = Math.Max(640, width);
        height = Math.Max(480, height);
        if (width == Width && height == Height)
        {
            return;
        }

        Width = width;
        Height = height;
        foreach (var window in _windows.Where(w => w is not MainWindow and not BackdropWindow))
        {
            window.X = Math.Clamp(window.X, 0, Math.Max(0, Width - window.Width));
            window.Y = Math.Clamp(window.Y, 0, Math.Max(0, Height - window.Height));
        }

        if (Settings.Modern && _instances.TryGetValue(typeof(BuildWindow), out var menu) && menu.Placed)
        {
            Place(menu); // its size and edge depend on the screen
        }

        if (State is null && _instances.TryGetValue(typeof(StartWindow), out var start))
        {
            Place(start);
        }

        Invalidate();
    }

    public bool IsPressed(UiWindow window, UiRect rect) =>
        _pressed is { } p && p.Window == window && p.Region.Rect == rect &&
        rect.Contains(MouseX - window.X, MouseY - window.Y);

    public Action<int, int> StartWindowDrag(UiWindow window) => (x, y) =>
    {
        _grab ??= (x, y);
        window.X = Math.Clamp(MouseX - _grab.Value.X, 20 - window.Width, Width - 20);
        window.Y = Math.Clamp(MouseY - _grab.Value.Y, 0, Height - 16);
    };

    /// <summary>The topmost window at a screen position (null if a modal window blocks it).</summary>
    public UiWindow? WindowAt(int x, int y)
    {
        for (var i = _windows.Count - 1; i >= 0; i--)
        {
            if (_windows[i].Bounds.Contains(x, y))
            {
                return _windows[i];
            }

            if (_windows[i].Modal)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>
    /// Moves the pointer to the nearest button of the topmost window in a direction (for a controller). False if
    /// no window is open that has buttons, so the cross can scroll the map instead.
    /// </summary>
    public bool FocusStep(int dx, int dy)
    {
        if (_windows.Count == 0 || _windows[^1] is MainWindow)
        {
            return false;
        }

        var window = _windows[^1];
        var targets = window.Regions.Where(r => r.Click is not null && r.Rect.Width > 0 && r.Rect.Height > 0)
            .Select(r => (X: window.X + r.Rect.X + (r.Rect.Width / 2), Y: window.Y + r.Rect.Y + (r.Rect.Height / 2)))
            .ToList();
        if (targets.Count == 0)
        {
            return false;
        }

        (int X, int Y)? best = null;
        var bestScore = double.MaxValue;
        var inside = window.Bounds.Contains(MouseX, MouseY);
        foreach (var t in targets)
        {
            double along = ((t.X - MouseX) * dx) + ((t.Y - MouseY) * dy);
            double across = Math.Abs(((t.X - MouseX) * dy) + ((t.Y - MouseY) * dx));
            if (inside && along < 3)
            {
                continue;
            }

            var score = inside ? along + (across * 2) : Math.Abs(t.X - (window.X + (window.Width / 2))) + Math.Abs(t.Y - (window.Y + (window.Height / 2)));
            if (score < bestScore)
            {
                bestScore = score;
                best = t;
            }
        }

        if (best is not { } target)
        {
            return true; // nothing further that way: stay
        }

        PointerMove(target.X, target.Y);
        return true;
    }

    public void PointerMove(int x, int y)
    {
        var dx = x - MouseX;
        var dy = y - MouseY;
        MouseX = x;
        MouseY = y;
        if (_pressed is { } p && p.Region.Drag is { } drag)
        {
            drag(x - p.Window.X, y - p.Window.Y);
        }
        else if (_rightDrag && (dx != 0 || dy != 0))
        {
            _rightMoved = true;
            Main?.Pan(-dx, -dy);
        }
        else if (_pressed is null && WindowAt(x, y) is MainWindow main)
        {
            main.MouseMoved();
        }

        Invalidate();
    }

    public void PointerDown(int x, int y, UiButton button)
    {
        PointerMove(x, y);
        var window = WindowAt(x, y);
        if (window is null)
        {
            return;
        }

        if (window.Floating && window is not MainWindow && _windows[^1] != window)
        {
            _windows.Remove(window);
            _windows.Add(window);
        }

        if (button != UiButton.Left)
        {
            if (button == UiButton.Right && Settings.Modern && window.Floating && window is not MainWindow)
            {
                window.Close();
                Invalidate();
            }
            else if (window is MainWindow)
            {
                _rightDrag = true;
                _rightMoved = false;
            }

            return;
        }

        var region = window.RegionAt(x - window.X, y - window.Y);
        if (region is null)
        {
            (window as MainWindow)?.MapPressed();
            return;
        }

        _pressed = (window, region);
        if (region.Sound is not null)
        {
            PlaySound(region.Sound);
        }

        region.Drag?.Invoke(x - window.X, y - window.Y);
        if (region.Repeat)
        {
            region.Click?.Invoke();
            _repeatTimer = RepeatDelay;
        }
    }

    public void PointerUp(int x, int y, UiButton button)
    {
        PointerMove(x, y);
        if (button != UiButton.Left)
        {
            if (_rightDrag && !_rightMoved)
            {
                Main?.ResetTool();
            }

            _rightDrag = false;
            return;
        }

        Main?.MapReleased();
        _grab = null;
        if (_pressed is not { } p)
        {
            return;
        }

        var inside = p.Region.Rect.Contains(x - p.Window.X, y - p.Window.Y);
        _pressed = null;
        if (inside && !p.Region.Repeat)
        {
            p.Region.Click?.Invoke();
        }

        Invalidate();
    }

    public void Wheel(int x, int y, int delta)
    {
        WindowAt(x, y)?.Wheel(x, y, delta);
        Invalidate();
    }

    /// <summary>Sideways wheel steps at a screen position; positive = to the right.</summary>
    public void WheelSideways(int x, int y, int delta)
    {
        WindowAt(x, y)?.ScrollSideways(delta);
        Invalidate();
    }

    /// <summary>Moves the map by screen pixels (touchpad gestures).</summary>
    public void ScrollMap(int x, int y, double dx, double dy)
    {
        if (WindowAt(x, y) is MainWindow main)
        {
            main.Pan(dx, dy);
        }
    }

    /// <summary>Zooms the map in (positive) or out, keeping the point under (x, y) in place.</summary>
    public void Zoom(int x, int y, int steps)
    {
        if (WindowAt(x, y) is MainWindow main)
        {
            main.ZoomBy(steps, x, y);
        }
    }

    public void KeyDown(UiKey key)
    {
        _heldKeys.Add(key);
        if (_windows.Count > 0 && _windows[^1].Key(key))
        {
            Invalidate();
            return;
        }

        if (State is null)
        {
            if (key == UiKey.Escape && Settings.Modern && _windows[^1] is OptionsWindow options)
            {
                options.Close();
                Invalidate();
            }

            return;
        }

        switch (key)
        {
            case UiKey.Space:
                if (Settings.Modern)
                {
                    SetSpeed(Paused ? Settings.GameSpeed : -1);
                }
                else
                {
                    SetPaused(!Paused);
                }

                break;
            case UiKey.Escape:
                if (_windows[^1] != Main)
                {
                    _windows[^1].Close();
                }
                else
                {
                    Main?.ResetTool();
                }

                break;
            case UiKey.Finance:
                Toggle(() => new FinanceWindow(this));
                break;
            case UiKey.Overview:
                Toggle(() => new OverviewWindow(this));
                break;
            case UiKey.Buildings:
                Toggle(() => new BuildingsWindow(this));
                break;
            case UiKey.BuildMenu:
                Toggle(() => new BuildWindow(this));
                break;
            case UiKey.Debug:
                ToggleDebug();
                break;
            case UiKey.Options:
                Toggle(() => new OptionsWindow(this));
                break;
            case UiKey.Road:
                Main?.SelectTool(ToolKind.Road);
                break;
            case UiKey.Demolish:
                Main?.SelectTool(ToolKind.Demolish);
                break;
            case UiKey.Info:
                Main?.ResetTool();
                break;
            case UiKey.Speed1:
                SetSpeed(0.4);
                break;
            case UiKey.Speed2:
                SetSpeed(0.65);
                break;
            case UiKey.Speed3:
                SetSpeed(0.95);
                break;
            case UiKey.FastForward when State is not null:
                FastForward();
                break;
            case UiKey.ZoomIn:
                Main?.ZoomBy(1);
                break;
            case UiKey.ZoomOut:
                Main?.ZoomBy(-1);
                break;
            case UiKey.ZoomReset:
                Main?.SetZoom(MapEnlargement);
                break;
            case UiKey.RotateLeft:
                Main?.Rotate(-1);
                break;
            case UiKey.RotateRight:
                Main?.Rotate(1);
                break;
            case UiKey.Save:
                SaveGame("Schnellspeicher");
                break;
            case UiKey.Layer when Settings.Modern:
                Main?.NextLayer();
                break;
            case UiKey.Problems when Settings.Modern && State is not null:
                Toggle(() => new ProblemsWindow(this));
                break;
            case UiKey.Minimap when Settings.Modern:
                Settings.Minimap = !Settings.Minimap;
                SaveSettings();
                break;
            case UiKey.Undo when Settings.Modern && State is not null:
                Undo();
                break;
        }

        Invalidate();
    }

    public void KeyUp(UiKey key) => _heldKeys.Remove(key);

    public bool IsHeld(UiKey key) => _heldKeys.Contains(key);

    /// <summary>True while the window on top takes typed text.</summary>
    public bool WantsText => _windows.Count > 0 && _windows[^1].WantsText;

    /// <summary>Opens or closes the debug menu of the modern interface.</summary>
    public void ToggleDebug()
    {
        if (!Settings.Modern)
        {
            ShowMessage("Das Debug-Menü gibt es nur in der modernen Oberfläche.");
        }
        else
        {
            Toggle(() => new DebugWindow(this));
        }
    }

    public void Character(char character)
    {
        if (_windows.Count > 0 && _windows[^1].Character(character))
        {
            Invalidate();
        }
    }

    // ------------------------------------------------------------------ loop

    private const double FigureInterval = 0.1;
    private double _figureTimer;

    public void Update(double seconds)
    {
        PollUpdates();
        PollSync();
        AdvanceFades(seconds);
        // the tune of the end of the game lasts as long as its form and film are on screen
        if (_endMusic.Length > 0 && !IsOpen<FinalWindow>() && !IsOpen<MovieWindow>())
        {
            _endMusic = string.Empty;
        }

        if (_pressed is { } p && p.Region.Repeat && p.Region.Rect.Contains(MouseX - p.Window.X, MouseY - p.Window.Y))
        {
            _repeatTimer -= seconds;
            if (_repeatTimer <= 0)
            {
                _repeatTimer = RepeatInterval;
                p.Region.Click?.Invoke();
                Invalidate();
            }
        }

        if (_messageTimer > 0)
        {
            _messageTimer -= seconds;
            if (_messageTimer <= 0)
            {
                Message = string.Empty;
                Invalidate();
            }
        }

        foreach (var window in _windows.ToArray())
        {
            window.Update(seconds);
        }

        for (var i = _notices.Count - 1; i >= 0; i--)
        {
            var left = _notices[i].Left - seconds;
            if (left <= 0)
            {
                _notices.RemoveAt(i);
                Invalidate();
            }
            else
            {
                _notices[i] = _notices[i] with { Left = left };
            }
        }

        if (State is null || Main is null)
        {
            return;
        }

        var speed = _heldKeys.Contains(UiKey.Shift) ? 900 : 420;
        var sx = (_heldKeys.Contains(UiKey.Right) ? 1 : 0) - (_heldKeys.Contains(UiKey.Left) ? 1 : 0);
        var sy = (_heldKeys.Contains(UiKey.Down) ? 1 : 0) - (_heldKeys.Contains(UiKey.Up) ? 1 : 0);
        if (sx != 0 || sy != 0)
        {
            Main.Pan(sx * speed * seconds, sy * speed * seconds);
        }

        State.CatastrophesEnabled = Settings.Catastrophes;
        if (_unseen.Count > 0 && !_windows.Any(w => w.Modal))
        {
            Open(() => new NewsWindow(this)).Show(_unseen.Dequeue());
        }

        if (Paused || _windows.Any(w => w.Modal))
        {
            FastForwarding = false;
            return;
        }

        if (FastForwarding)
        {
            RunFastForward();
            return;
        }

        _figureTimer += Math.Min(seconds, 0.25);
        while (_figureTimer >= FigureInterval)
        {
            _figureTimer -= FigureInterval;
            if (Main is { } view)
            {
                State.FigureFocus = view.CenterCell;
            }

            State.AnimateFigures();
            if (State.Figures.Count > 0)
            {
                Invalidate();
            }
        }

        _dayAccumulator += Math.Min(seconds, 0.25) * Settings.DaysPerSecond;
        while (_dayAccumulator >= 1 && _unseen.Count == 0)
        {
            _dayAccumulator -= 1;
            StepDay();
        }
    }

    // One day of the game with what follows from it: the yearly balance, the end of the game, the auto-save.
    private void StepDay()
    {
        if (State is null)
        {
            return;
        }

        var before = State.GoalStatus;
        var year = State.Date.Year;
        var month = State.Date.Month;
        State.AdvanceDay();
        if (State.Date.Year != year && Settings.YearBalance && State.History.Count > 2)
        {
            Open<FinanceWindow>(() => new FinanceWindow(this)).Page = FinancePage.Balance;
        }

        // after the balance, so that the end of the game is told on top of it
        if (State.GoalStatus != before)
        {
            var won = State.GoalStatus == GoalStatus.Won;
            ShowEnd(State, won);
            PlayFilm(won ? State.Goal.Scenario?.WinningFilm ?? ScenarioDefinition.StandardFilm : ScenarioDefinition.LostFilm);
        }

        AutoSaveAfterDay(month);
        Invalidate();
    }

    public RgbaImage Render()
    {
        var scale = Settings.Modern ? PixelScale : 1;
        var (width, height) = (UiCanvas.ToPixels(Width, scale), UiCanvas.ToPixels(Height, scale));
        if (_frame.Width != width || _frame.Height != height)
        {
            _frame = new RgbaImage(width, height);
        }

        if (_paintedModern != Settings.Modern || _paintedToolbar != Settings.Toolbar)
        {
            PlaceAnew();
        }

        var canvas = new UiCanvas(_frame, scale);
        canvas.Fill(0, 0, Width, Height, new UiColor(0, 0, 0));
        var windows = _windows.ToArray();
        foreach (var window in windows.Skip(Math.Max(0, Array.FindLastIndex(windows, w => w.CoversScreen))))
        {
            var fade = FadeOf(window);
            var before = Before(window, fade, out var pixels);
            if (Settings.Modern && window.Floating && window is not MainWindow)
            {
                canvas.Shadow(window.Bounds, Theme.Radius, 16, 120);
            }

            window.Paint(canvas);
            if (before is not null)
            {
                MixBack(before, pixels, fade);
            }
        }

        DrawGhosts();
        DrawHelp(canvas);
        Dirty = false;
        return _frame;
    }

    /// <summary>A news notice and the seconds it stays.</summary>
    public sealed record Notice(NewsItem Item, double Left);

    // The two looks have windows of different sizes, and the windows keep clear of the tool buttons.
    private void PlaceAnew()
    {
        _paintedModern = Settings.Modern;
        _paintedToolbar = Settings.Toolbar;
        foreach (var window in _instances.Values)
        {
            window.Placed = false;
        }

        foreach (var window in _windows.Where(w => w is not MainWindow and not BackdropWindow and not MovieWindow))
        {
            Place(window);
            window.Placed = true;
        }
    }

    private void DrawHelp(UiCanvas canvas)
    {
        if (!Settings.ButtonHelp || TouchMode || WindowAt(MouseX, MouseY) is not { } window ||
            window.RegionAt(MouseX - window.X, MouseY - window.Y) is not { Help: { Length: > 0 } help } region)
        {
            return;
        }

        if (Settings.Modern)
        {
            DrawModernHelp(canvas, window, region.Rect, help);
            return;
        }

        var width = Font.Measure(help) + 24;
        var x = Math.Clamp(window.X + region.Rect.X + ((region.Rect.Width - width) / 2), 0, Math.Max(0, Width - width));
        var y = window.Y + region.Rect.Bottom + 1;
        if (y + 16 > Height)
        {
            y = window.Y + region.Rect.Y - 17;
        }

        var strip = Assets.Image("HELP");
        canvas.Tile(strip, new UiRect(0, 0, strip.Width - 1, 15), new UiRect(x, y, width, 15));
        Font.DrawCentered(canvas, help, x, x + width - 1, y + 1);
    }

    private void DrawModernHelp(UiCanvas canvas, UiWindow window, UiRect region, string help)
    {
        var type = ModernFont.Shared;
        var width = type.Measure(help, FontFace.Small) + 18;
        var x = Math.Clamp(window.X + region.X + ((region.Width - width) / 2), 4, Math.Max(4, Width - width - 4));
        var y = window.Y + region.Y - 28;
        if (y < 4)
        {
            y = window.Y + region.Bottom + 6;
        }

        var rect = new UiRect(x, y, width, 22);
        canvas.Frost(rect, Theme.SmallRadius, Theme.Panel, (int)Math.Round(Settings.WindowOpacity * 255)); // like the windows
        canvas.Outline(rect, Theme.SmallRadius, Theme.White, 50);
        type.Draw(canvas, help, x + 9, y + 2, Theme.Text, FontFace.Small);
    }

    // ------------------------------------------------------------------ formatting

    private static readonly NumberFormatInfo German = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    public static string Number(long value) => value.ToString("#,0", German);

    public static string Decimal(double value) => value.ToString("0.00", German);

    /// <summary>The sign of the Holiday-Credits in the modern font: an H with two strokes (not in the original).</summary>
    public const string CreditsSign = "\ue000";

    private bool ShowsCredits => Settings.Modern && Settings.Credits;

    public string Currency => ShowsCredits ? CreditsSign : Assets.TextAfter("HAUPTSCH.TXT", "TextWaehrung=", 1, "DM");

    /// <summary>A text of the game data with the currency in use; the amounts stay the same.</summary>
    public string Localize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = UiText.Translate(text);
        return ShowsCredits ? GermanMark().Replace(text, CreditsSign) : text;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"\bDM\b")]
    private static partial System.Text.RegularExpressions.Regex GermanMark();

    public string Money(long value) => $"{Number(value)} {Currency}";

    public string MonthName(int month) =>
        Assets.Text("MONATE.TXT", month - 1, CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month));

    public string FormatDate(DateOnly date) => $"{date.Day}. {MonthName(date.Month)} {DisplayYear(date.Year)}";

    /// <summary>The modern interface plays thirty years later: 1996 is shown as 2026 (the simulation keeps 1996).</summary>
    public const int ModernYearShift = 30;

    /// <summary>A year of the game as the current interface shows it.</summary>
    public int DisplayYear(int year) => Settings.Modern ? year + ModernYearShift : year;

    public static UiColor PlayerRgb(int index) => (index & 7) switch
    {
        0 => new UiColor(255, 255, 0),
        1 => new UiColor(255, 167, 0),
        2 => new UiColor(255, 0, 127),
        3 => new UiColor(183, 0, 255),
        4 => new UiColor(255, 115, 255),
        5 => new UiColor(0, 227, 227),
        6 => new UiColor(0, 0, 255),
        _ => new UiColor(0, 255, 119),
    };
}
