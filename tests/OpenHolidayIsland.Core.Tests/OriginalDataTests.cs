using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Media;
using OpenHolidayIsland.Core.Platform;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui;
using OpenHolidayIsland.Core.Ui.Windows;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

/// <summary>
/// Checks against a local original installation (OPENHOLIDAYISLAND_DATA or data/cd). Without one these tests
/// pass without doing anything.
/// </summary>
public sealed class OriginalDataTests
{
    private static string? Install()
    {
        var explicitPath = Environment.GetEnvironmentVariable("OPENHOLIDAYISLAND_DATA");
        if (!string.IsNullOrEmpty(explicitPath))
        {
            return explicitPath;
        }

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = TestData.Disc(dir.FullName, "cd");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    [Fact]
    public void Every_scenario_is_covered_by_the_file_layout_to_the_last_byte()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var installation = GameDataInstallation.Open(root);
        foreach (var scenario in installation.EnumerateScenarios())
        {
            using var buffer = new MemoryStream();
            using (var stream = installation.Files.OpenRead(scenario))
            {
                stream.CopyTo(buffer);
            }

            var file = buffer.ToArray();
            var layout = LegacyFileLayout.TryRead(file);

            Assert.True(layout is not null, scenario);
            var islands = layout[LegacyFileLayout.Islands];
            Assert.Equal(LegacyScenarioState.ListOffset + 2, islands.Offset);
            Assert.Equal(0, islands.Length % LegacyFileLayout.IslandSize);
        }
    }

    [Fact]
    public void Slope_shapes_follow_from_the_vertex_heights_in_every_scenario()
    {
        if (Install() is not { } root)
        {
            return;
        }

        foreach (var scenario in GameDataInstallation.Open(root).EnumerateScenarios())
        {
            var grids = GameSession.Start(root, scenario).RuntimeGrids;
            var h = grids[0];
            var wrong = 0;
            for (var r = 2; r <= 248; r++)
            {
                for (var c = 2; c <= 248; c++)
                {
                    if (Terrain.ShapeFor(h.GetValue(r - 1, c - 1), h.GetValue(r - 1, c), h.GetValue(r, c - 1), h.GetValue(r, c))
                        != grids[3].GetValue(r, c))
                    {
                        wrong++;
                    }
                }
            }

            Assert.True(wrong == 0, $"{scenario}: {wrong} cells differ");
        }
    }

    [Fact]
    public void Settlement_weights_and_location_maps_are_read_from_the_original_files()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var installation = GameDataInstallation.Open(root);
        var weights = EconomyWeights.Load(installation);
        Assert.Equal(new Weight(2, 3, 0, 255), weights[WeightIndex.HouseLocation]);
        Assert.Equal(1000, weights.MaxPrice[1]);
        foreach (var scenario in installation.EnumerateScenarios())
        {
            var location = GameSession.Start(root, scenario).Location.Values.ToArray();
            Assert.True(location.Count(v => v == LocationMap.Neutral) > 4000, scenario);
            Assert.True(location.Count(v => v > 200) > 100, scenario);
        }
    }

    [Fact]
    public void Every_scenario_brings_its_buildings_and_owners()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var installation = GameDataInstallation.Open(root);
        var tables = Graphics.GraphicsTables.Load(installation);
        foreach (var scenario in installation.EnumerateScenarios())
        {
            var session = GameSession.Start(root, scenario);
            var stored = session.Scenario.State;
            Assert.True(stored is { Buildings.Count: > 30 }, scenario);

            var state = new GameState(session, GameRules.Load(installation, tables, session.BuildingCatalog));
            var matching = stored.Buildings.Count(b => state.BuildingAt(b.Row, b.Col) is { } placed
                && placed.Charge == b.Charge && placed.CurrentStars == b.Stars && state.Connection(placed) == b.Connection);
            Assert.True(matching >= stored.Buildings.Count * 9 / 10, $"{scenario}: {matching} of {stored.Buildings.Count}");
        }
    }

    [Fact]
    public void Every_window_of_the_game_screen_paints_and_every_music_track_renders()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.Render();
            ui.Open(() => new StartWindow(ui)).ScenarioPage = true;
            ui.Render();
            // "Touristenfalle": in some scenarios the event list leaves the new buildings switched off.
            ui.StartScenario(ui.Installation.EnumerateScenarios().Single(s => s.Contains("URLAUBER", StringComparison.OrdinalIgnoreCase)));
            ui.Open(() => new FinanceWindow(ui));
            ui.Open(() => new OverviewWindow(ui));
            ui.Open(() => new BuildingsWindow(ui));
            ui.Open(() => new OptionsWindow(ui));
            ui.Open(() => new FileWindow(ui));
            ui.Open(() => new NewsWindow(ui));
            ui.Open(() => new SabotageWindow(ui));
            ui.Open(() => new InfoWindow(ui)).Show(100, 100);
            ui.Open(() => new ExitWindow(ui));
            for (var category = 0; category < 12; category++)
            {
                if (category != 7)
                {
                    ui.Open(() => new BuildWindow(ui)).ShowCategory(category);
                    ui.Render();
                }
            }

            foreach (var page in Enum.GetValues<FinancePage>())
            {
                ui.Open(() => new FinanceWindow(ui)).Page = page;
                ui.Render();
            }

            for (var day = 0; day < 400; day++)
            {
                ui.State!.AdvanceDay();
            }

            ui.Render();
            var news = new List<NewsItem>();
            ui.State!.NewsPublished += news.Add;
            for (var day = 0; day < 700; day++)
            {
                ui.State.AdvanceDay();
            }

            Assert.Contains(17, ui.State.UnlockedTypes); // the villa appears after about a year
            Assert.Contains(17, ui.State.BuildMenuTypes(0));
            if (!news.Any(n => n.Offer == NewsOffer.Auction))
            {
                Assert.True(ui.State.DebugOpenAuction(10)); // whether an auction falls in these days is chance
            }

            foreach (var item in news)
            {
                Assert.NotEmpty(ui.NewsText(item));
                ui.Open(() => new NewsWindow(ui)).Show(item);
                ui.Update(0.2);
                ui.Render();
            }

            Assert.Contains(news, n => n.Offer == NewsOffer.Auction);
            foreach (var zoom in MainWindow.ZoomLevels)
            {
                ui.Main!.SetZoom(zoom);
                ui.Render();
            }

            // Every open window once in the original look and back.
            ui.Open(() => new SabotageWindow(ui));
            ui.Open(() => new FileWindow(ui));
            ui.Open(() => new OptionsWindow(ui));
            ui.Settings.Modern = false;
            ui.Render();
            ui.Settings.Modern = true;
            ui.Render();
            ui.PlayIntro();
            ui.Update(1);
            ui.Render();

            var save = ui.SaveGame("test");
            ui.LoadGame(save);
            Assert.NotNull(ui.State);

            foreach (var (_, file) in OptionsWindow.Tracks)
            {
                using var midi = ui.Installation.Files.OpenRead($"{ui.Installation.RootPrefix}MUSIK/{file}");
                Assert.True(MidiSynthesizer.Render(midi, 8000).Samples.Length > 8000, file);
            }

            using var wave = ui.Installation.Files.OpenRead($"{ui.Installation.RootPrefix}SOUND/HAMMER.WAV");
            Assert.NotEmpty(PcmAudio.ReadWave(wave).Samples);
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Sounds_and_music_of_the_original_reach_the_mixer()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var warnings = new List<string>();
        var mixer = new AudioMixer();
        var audio = new GameAudio(GameDataInstallation.Open(root), mixer, warnings.Add);
        var settings = new UiSettings();
        var output = new short[2 * 44100];

        audio.Play("HAMMER");
        audio.Update(settings, string.Empty);
        mixer.Read(output);
        Assert.Contains(output, s => s != 0);

        var music = OptionsWindow.Tracks[1].File;
        audio.Update(settings, music);
        await audio.Rendering!;
        audio.Update(settings, music);
        Array.Clear(output);
        mixer.Read(output);
        mixer.Read(output);
        Assert.Contains(output, s => s != 0);
        Assert.Empty(warnings);

        // a bank that cannot be read leaves the title to the own synthesizer
        audio.Update(settings, music, "/no/such/bank.sf2");
        await audio.Rendering!;
        audio.Update(settings, music, "/no/such/bank.sf2");
        Array.Clear(output);
        mixer.Read(output);
        mixer.Read(output);
        Assert.Contains(output, s => s != 0);
        Assert.Single(warnings);

        // with the bank of the player, where one is installed
        if (SoundFonts.Find(SoundFonts.Folders(AppPaths.SaveDirectory())) is [var bank, ..])
        {
            audio.Update(settings, music, bank);
            await audio.Rendering!;
            audio.Update(settings, music, bank);
            Array.Clear(output);
            mixer.Read(output);
            mixer.Read(output);
            Assert.Contains(output, s => s != 0);
            Assert.Single(warnings);
        }
    }

    [Fact]
    public void F11_switches_the_full_screen_and_the_choice_is_kept()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var ui = new GameUi(root, saves);
        var keyboard = new KeyboardInput();

        keyboard.Down(ui, HostKey.F11, repeat: false);
        keyboard.Down(ui, HostKey.F11, repeat: true); // holding the key does not flicker
        keyboard.Up(ui, HostKey.F11);

        Assert.True(ui.Settings.Fullscreen);
        Assert.True(new GameUi(root, saves).Settings.Fullscreen);
        Directory.Delete(saves, recursive: true);
    }

    [Fact]
    public void The_game_saves_itself_each_month_and_when_it_is_left()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var ui = new GameUi(root, saves);
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        ui.Settings.AutoSaveKeep = 2;
        ui.Settings.GameSpeed = 1;
        ui.Settings.Catastrophes = false;
        var start = ui.State!.Date;
        for (var i = 0; i < 100_000 && ui.State.Date < start.AddMonths(4); i++)
        {
            // answer whatever opens, so that time goes on
            while (ui.Windows[^1] != ui.Main)
            {
                ui.Windows[^1].Close();
            }

            ui.SetPaused(false);
            ui.Update(0.25);
        }

        Assert.Equal(
            ["Autosave 1", "Autosave 2"],
            ui.SaveFiles().Select(Path.GetFileNameWithoutExtension).Order());
        Assert.Equal(Path.GetFileNameWithoutExtension(ui.SaveFiles()[0]), GameUi.AutoSaveName(1));

        var date = ui.State.Date;
        ui.ShowStartScreen();
        ui.LoadGame(Path.Combine(ui.GamesDirectory, GameUi.ExitSave + ".ohsave"));
        Assert.Equal(date, ui.State!.Date);
        Directory.Delete(saves, recursive: true);
    }

    [Fact]
    public void Panels_of_the_modern_screen_keep_clicks_away_from_the_map()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        ui.Render(); // the start menu with its pictures
        ui.SetScreenSize(1280, 800);
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        while (ui.Windows[^1] != ui.Main)
        {
            ui.Windows[^1].Close();
        }

        ui.Render();
        Assert.True(MainWindow.OneBar(ui));
        ui.PointerMove(640, 400);
        Assert.NotNull(ui.Main!.HoverCell());
        ui.PointerMove(40, 30); // key figures in the one bar
        ui.Render();
        Assert.Null(ui.Main.HoverCell());
        ui.PointerMove(330, 30); // the bar between figures and tools
        ui.Render();
        Assert.Null(ui.Main.HoverCell());

        ui.Settings.Modern = false;
        ui.Render();
        Assert.Equal(60, ui.Main.MapArea.Y);
    }

    [Fact]
    public void A_resumed_game_keeps_the_accounts_and_the_goal_of_its_file()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var installation = GameDataInstallation.Open(root);
        var tables = Graphics.GraphicsTables.Load(installation);
        var session = GameSession.Start(root, "SZENARIO/KOENIG.HIS");
        var rules = GameRules.Load(installation, tables, session.BuildingCatalog);
        var stored = session.Scenario.State!;
        Assert.Equal(3, stored.ScenarioNumber);
        Assert.Equal(2_000_000, stored.MaxDebt);
        Assert.Equal((1061, 206, 0), stored.IslandGreens[0]); // the island without buildings: area, green, built
        foreach (var scenario in installation.EnumerateScenarios())
        {
            var file = GameSession.Start(root, scenario).Scenario.State!;
            Assert.Equal(ScenarioDefinition.Find(scenario)?.Opponents, file.Opponents);
        }

        var started = new GameState(session, rules);
        Assert.Equal(20_000_000, started.Money); // easy: twice the 2 000 000 units of the file, half of that as cash
        Assert.Equal(started.MaxDebt / 2, started.Money);

        var resumed = new GameState(GameSession.Start(root, "SZENARIO/KOENIG.HIS"), rules, resume: true);
        Assert.Equal(stored.OwnerStates[0].Money * 10, resumed.Money);
        Assert.Equal(stored.OwnerStates[0].Loan * 10, resumed.Loan);
        Assert.Equal(20_000_000, resumed.MaxDebt);
        Assert.Equal(3, resumed.Goal.Scenario?.Number);
    }

    [Fact]
    public void After_a_tune_the_next_track_switched_on_follows_and_the_chosen_one_stays_on()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var settings = ui.Settings;
        settings.MusicTrack = 5;
        settings.ToggleTrack(5);
        Assert.True(settings.TrackOn(5));

        settings.ToggleTrack(6);
        settings.ToggleTrack(0);
        ui.NextTrack();
        Assert.Equal(1, settings.MusicTrack);

        settings.TracksOff = 0b111_1111;
        ui.NextTrack();
        Assert.Equal(1, settings.MusicTrack); // alone in the sequence: it starts again
    }

    [Fact]
    public void The_modern_interface_shows_the_years_thirty_years_later()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        var date = new DateOnly(1996, 1, 16);
        ui.Settings.Modern = true;
        Assert.EndsWith("2026", ui.FormatDate(date), StringComparison.Ordinal);
        ui.Settings.Modern = false;
        Assert.EndsWith("1996", ui.FormatDate(date), StringComparison.Ordinal);
    }

    [Fact]
    public void The_compass_window_chooses_the_view_and_the_corner_switches_it()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        ui.Settings.Modern = false;
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        while (ui.Windows[^1] is not MainWindow)
        {
            ui.Windows[^1].Close();
        }

        ui.Render();
        void Click(int x, int y)
        {
            ui.PointerMove(x, y);
            ui.PointerDown(x, y, UiButton.Left);
            ui.PointerUp(x, y, UiButton.Left);
            ui.Render();
        }

        Click(ui.Width - 8, ui.Height - 8); // the corner between the scroll bars
        var compass = ui.Find<CompassWindow>();
        Assert.NotNull(compass);
        Assert.Equal((ui.Width - 60, 0), (compass.X, compass.Y));

        Click(compass.X + 13, compass.Y + 46); // west
        Assert.Equal(1, ui.Main!.Rotation);
        Assert.Equal(1, ui.State!.View);
        Click(compass.X + 30, compass.Y + 29); // north
        Assert.Equal(2, ui.State.View);
        Click(compass.X + 30, compass.Y + 63); // south
        Assert.Equal(0, ui.State.View);

        Click(ui.Width - 8, ui.Height - 8);
        Assert.False(ui.IsOpen<CompassWindow>());
    }

    [Fact]
    public void The_debug_menu_changes_every_parameter_and_takes_typed_values()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        var parameters = DebugParameters.For(ui);
        Assert.Equal(parameters.Count, parameters.Select(p => (p.Group, p.Name)).Distinct().Count());
        foreach (var p in parameters)
        {
            var before = p.Get();
            p.Apply(before + p.Step);
            Assert.True(p.Get() == before + p.Step || before + p.Step > p.Max || before < p.Min || Math.Abs(p.Get() - before - p.Step) < 0.01, p.Name);
            p.Set(before);
        }

        parameters.Single(p => p.Name == "Straße bauen").Apply(12_345);
        Assert.Equal(12_345, ui.State!.Economy.RoadCost);

        ui.ToggleDebug();
        ui.Render();
        var window = ui.Find<DebugWindow>()!;
        Assert.False(KeyboardInput.IsTyping(ui));
        Assert.NotEmpty(window.Parameters);
    }

    [Fact]
    public void The_modern_interface_counts_in_credits_and_the_original_in_marks()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        Assert.Equal($"1.500 {GameUi.CreditsSign}", ui.Money(1500));
        Assert.Equal($"500 {GameUi.CreditsSign} und DMX", ui.Localize("500 DM und DMX"));
        Assert.True(Core.Ui.Modern.ModernFont.Shared.Measure(GameUi.CreditsSign) > Core.Ui.Modern.ModernFont.Shared.Measure("H"));

        ui.Settings.Modern = false;
        Assert.Equal("1.500 DM", ui.Money(1500));
        ui.Settings.Modern = true;
        ui.Settings.Credits = false;
        Assert.Equal("1.500 DM", ui.Money(1500));
    }

    [Fact]
    public void The_wheel_scrolls_or_zooms_the_map_as_chosen()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        ui.SetScreenSize(800, 600);
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        while (ui.Windows[^1] != ui.Main)
        {
            ui.Windows[^1].Close();
        }

        ui.Render();
        var pointer = new PointerInput();
        var start = ui.Main!.CenterY;
        pointer.Wheel(ui, 400, 300, 0, -1, control: false, shift: false);
        ui.Main!.SettleZoom();
        Assert.True(ui.Main.CenterY > start);
        Assert.Equal(1, ui.Main.Zoom);

        ui.Settings.WheelZooms = true;
        start = ui.Main.CenterY;
        pointer.Wheel(ui, 400, 300, 0, 1, control: false, shift: false);
        ui.Main!.SettleZoom();
        Assert.Equal(1.5, ui.Main.Zoom);
        start = ui.Main.CenterY;
        pointer.Wheel(ui, 400, 300, 0, -1, control: true, shift: false);
        ui.Main!.SettleZoom();
        Assert.Equal(1.5, ui.Main.Zoom);
        Assert.True(ui.Main.CenterY > start);
    }

    [Theory]
    [InlineData(842, 552)]
    [InlineData(640, 480)]
    public void The_modern_tool_buttons_move_to_the_chosen_edge_and_the_build_menu_keeps_clear(int width, int height)
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        ui.SetScreenSize(width, height);
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        var menu = ui.Open(() => new BuildWindow(ui));
        menu.ShowCategory(0);
        foreach (var side in Enum.GetValues<ToolbarSide>())
        {
            ui.Settings.Toolbar = side;
            ui.Render();

            // the dock is the largest panel of the main screen along its edge
            var dock = ui.Main!.Regions.Select(r => r.Rect).Where(r => r.Width > 80 && r.Height >= 50).MaxBy(r => r.Width * r.Height);
            Assert.True(dock.X >= 0 && dock.Y >= 0 && dock.Right <= width && dock.Bottom <= height, $"{side}: dock {dock}");
            Assert.True(side switch
            {
                ToolbarSide.Left => dock.X < 20 && dock.Height > dock.Width,
                ToolbarSide.Right => dock.Right > width - 20 && dock.Height > dock.Width,
                ToolbarSide.Top => dock.Y < 20 && dock.Width > dock.Height,
                _ => dock.Bottom > height - 20 && dock.Width > dock.Height,
            }, $"{side}: dock {dock}");
            Assert.True(menu.X >= 0 && menu.Y >= 0 && menu.Bounds.Right <= width && menu.Bounds.Bottom <= height, $"{side}: menu {menu.Bounds}");
            Assert.True(menu.Bounds.Intersect(dock) is { Width: 0 } or { Height: 0 }, $"{side}: menu {menu.Bounds} over dock {dock}");
        }
    }

    [Fact]
    public void Every_news_group_shows_a_picture_on_the_television()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        ui.SetScreenSize(800, 600);
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        ui.Settings.Modern = false;
        ui.Settings.Animations = false; // films carry their own picture
        var empty = new List<int>();
        // 34-36 are unused placeholders of the data ("#..." texts)
        foreach (var group in Enumerable.Range(0, 90).Where(g => g is < 34 or > 36))
        {
            var tv = ui.Open(() => new NewsWindow(ui));
            tv.Show(new NewsItem(ui.State!.Date, group, 0, EventKind.Contest, -1, NewsOffer.None, 0));
            var frame = ui.Render();

            // the picture box of the studio is a single colour while nothing is in it
            var colours = new HashSet<(byte, byte, byte)>();
            for (var y = tv.Y + 16 + 76; y < tv.Y + 16 + 192; y += 4)
            {
                for (var x = tv.X + 58; x < tv.X + 174; x += 4)
                {
                    var o = ((y * frame.Width) + x) * 4;
                    colours.Add((frame.Pixels[o], frame.Pixels[o + 1], frame.Pixels[o + 2]));
                }
            }

            if (colours.Count < 3)
            {
                empty.Add(group);
            }

            tv.Close();
        }

        Assert.Empty(empty);
    }

    [Fact]
    public void Typing_and_wheel_input_drive_the_original_screens()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var ui = new GameUi(root, saves);
        var keyboard = new KeyboardInput();
        ui.PlayerName = string.Empty;
        KeyboardInput.Text(ui, "J\u00fcrgen\u20ac");
        keyboard.Down(ui, HostKey.Backspace, repeat: false);
        keyboard.Down(ui, HostKey.Backspace, repeat: true);
        Assert.Equal("J\u00fcrg", ui.PlayerName);

        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        while (ui.Windows[^1] != ui.Main)
        {
            ui.Windows[^1].Close();
        }

        ui.Render();
        var pointer = new PointerInput();
        var main = ui.Main!;
        pointer.Wheel(ui, 320, 240, 0, 1, control: true, shift: false);
        ui.Main!.SettleZoom();
        Assert.True(main.Zoom > 1);
        pointer.Wheel(ui, 320, 240, 0, -0.5, control: true, shift: false);
        ui.Main!.SettleZoom();
        Assert.True(main.Zoom > 1);
        pointer.Wheel(ui, 320, 240, 0, -0.5, control: true, shift: false);
        ui.Main!.SettleZoom();
        Assert.Equal(1, main.Zoom);
    }

    [Fact]
    public void Only_the_modern_interface_repeats_the_goal_when_a_scenario_starts()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            var scenario = ui.Installation.EnumerateScenarios()[0];
            ui.Settings.Modern = false;
            ui.StartScenario(scenario);
            Assert.False(ui.IsOpen<MessageWindow>()); // the original goes straight into the game
            ui.Settings.Modern = true;
            ui.StartScenario(scenario);
            Assert.True(ui.IsOpen<MessageWindow>());
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void The_modern_interface_steps_through_the_colour_layers_and_opens_the_problem_list()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.Settings.Modern = false;
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            ui.KeyDown(UiKey.Layer);
            ui.KeyDown(UiKey.Problems);
            Assert.Equal(MapLayer.None, ui.Main!.Layer); // the original has neither
            Assert.False(ui.IsOpen<ProblemsWindow>());

            ui.Settings.Modern = true;
            foreach (var expected in new[] { MapLayer.Utilisation, MapLayer.Condition, MapLayer.Connection, MapLayer.Location, MapLayer.None })
            {
                ui.KeyDown(UiKey.Layer);
                Assert.Equal(expected, ui.Main.Layer);
            }

            ui.KeyDown(UiKey.Problems);
            Assert.True(ui.IsOpen<ProblemsWindow>());
            Assert.Equal(MapLayer.Condition, ProblemsWindow.LayerFor(ProblemKind.PoorCondition));
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void Undo_takes_back_a_road_on_the_same_day_and_the_minimap_is_drawn()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.Settings.Modern = true;
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            var state = ui.State!;
            var money = state.TotalWorth;

            ui.BeginUndoStep();
            var cell = Enumerable.Range(20, 200).SelectMany(r => Enumerable.Range(20, 200).Select(c => (r, c)))
                .First(p => !state.IsRoad(p.r, p.c) && state.BuildRoad(p.r, p.c) == BuildResult.Ok);
            ui.EndUndoStep();
            Assert.True(ui.CanUndo);

            Assert.Equal(UiKey.Undo, KeyboardInput.Map(HostKey.Z, typing: false));
            ui.Undo();
            Assert.NotSame(state, ui.State);
            Assert.False(ui.State!.IsRoad(cell.r, cell.c));
            Assert.Equal(money, ui.State.TotalWorth);
            Assert.False(ui.CanUndo);

            // a stroke without a change leaves nothing to undo
            ui.BeginUndoStep();
            ui.EndUndoStep();
            Assert.False(ui.CanUndo);

            Assert.True(ui.Settings.Minimap);
            ui.Render();
            Assert.Equal(UiKey.Minimap, KeyboardInput.Map(HostKey.N, typing: false));
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void The_end_tune_is_followed_by_the_end_loop_and_the_credits_open()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            ui.ShowEndOfGame(won: true);
            Assert.True(ui.IsOpen<FinalWindow>());
            Assert.Equal("GEWONN.MID", ui.MusicFile);
            Assert.True(ui.MusicOnce);

            ui.MusicFinished();
            Assert.Equal("ENDELOOP.MID", ui.MusicFile);
            Assert.False(ui.MusicOnce); // repeats

            ui.MusicFinished();
            Assert.Equal("ENDELOOP.MID", ui.MusicFile);

            foreach (var modern in new[] { false, true })
            {
                ui.Settings.Modern = modern;
                ui.Open(() => new CreditsWindow(ui));
                ui.Render();
                Assert.True(ui.IsOpen<CreditsWindow>());
                ui.KeyDown(UiKey.Escape);
                Assert.False(ui.IsOpen<CreditsWindow>());
            }
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void Modern_windows_fade_and_the_zoom_glides_only_in_the_game()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves) { SmoothTransitions = true };
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            ui.Settings.Modern = true;
            ui.Settings.Animations = true;
            var plain = ui.Render().Pixels.ToArray();

            ui.Open(() => new CreditsWindow(ui));
            var first = ui.Render().Pixels.ToArray();
            Assert.True(ui.Transitioning);
            ui.Update(1); // the fade is over
            Assert.False(ui.Transitioning);
            var full = ui.Render().Pixels.ToArray();
            Assert.NotEqual(first, full); // the first frame was still fading in

            ui.KeyDown(UiKey.Escape);
            Assert.False(ui.IsOpen<CreditsWindow>());
            Assert.True(ui.Transitioning);
            Assert.NotEqual(plain, ui.Render().Pixels.ToArray()); // its picture fades out
            ui.Update(1);
            Assert.False(ui.Transitioning);

            var main = ui.Main!;
            main.ZoomBy(1);
            Assert.Equal(1, main.Zoom); // still gliding
            ui.Render();
            for (var i = 0; i < 60; i++)
            {
                ui.Update(1.0 / 60);
                ui.Render();
            }

            Assert.Equal(1.5, main.Zoom);
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void The_news_is_spoken_after_the_jingle_by_the_speaker_of_its_variant()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            var sounds = new List<string>();
            ui.SoundRequested += sounds.Add;
            var item = new NewsItem(ui.State!.Date, 5, 1, default, -1, NewsOffer.None, 0);
            ui.Open(() => new NewsWindow(ui)).Show(item);
            Assert.Equal(["NEWSKURZ"], sounds);
            Assert.True(ui.SoundSeconds("NEWSKURZ") > 0);
            for (var i = 0; i < 300; i++)
            {
                ui.Update(1.0 / 30);
                ui.Render();
            }

            Assert.Equal(["NEWSKURZ", "SPRADEU2/oelpest"], sounds);

            ui.Settings.Speech = false;
            Assert.Equal(0, ui.SpeakNews(item));

            // the English version names its speech folders SPRACHE1-3
            var english = Path.Combine(Path.GetDirectoryName(root)!, "cd-en");
            if (Directory.Exists(english))
            {
                var en = new GameUi(english, saves);
                Assert.Equal("SPRACHE", en.SpeechFolder);
                Assert.True(en.SoundSeconds("SPRACHE2/oelpest") > 0);
            }
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void The_eye_of_the_television_shows_the_place_of_the_news_and_goes_back()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            var main = ui.Main!;
            var before = (main.CenterX, main.CenterY);
            var item = new NewsItem(ui.State!.Date, 5, 0, default, -1, NewsOffer.None, 0, new MapPoint(200, 40));
            foreach (var modern in new[] { false, true })
            {
                ui.Settings.Modern = modern;
                var tv = ui.Open(() => new NewsWindow(ui));
                tv.Show(item);
                ui.Render();
                ui.KeyDown(UiKey.Enter); // the eye
                Assert.True(tv.ShowingPlace);
                Assert.NotEqual(before, (main.CenterX, main.CenterY));
                ui.Render();
                tv.ShowPlace();
                Assert.False(tv.ShowingPlace);
                Assert.Equal(before, (main.CenterX, main.CenterY));
                ui.KeyDown(UiKey.Escape);
                Assert.False(ui.IsOpen<NewsWindow>());
            }

            // without a place Enter switches off
            ui.Open(() => new NewsWindow(ui)).Show(item with { Place = null });
            ui.KeyDown(UiKey.Enter);
            Assert.False(ui.IsOpen<NewsWindow>());
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void English_composed_texts_and_the_pound_replace_the_German_ones()
    {
        try
        {
            UiText.UseEnglish(true, "£");
            Assert.Equal("Problems", UiText.Translate("Probleme"));
            Assert.Equal("Occupancy 50 %   Condition 70 %", UiText.Translate("Auslastung 50 %   Zustand 70 %"));
            Assert.Equal("Camping Site: decaying", UiText.Translate("Camping Site: verfallen"));
            Assert.Equal("£/W", UiText.Translate("DM/W"));
            Assert.Equal("Rent £/W", UiText.Translate("Miete DM/W"));
            Assert.Equal("Camping Site", UiText.Translate("Camping Site"));
            UiText.UseEnglish(false);
            Assert.Equal("Probleme", UiText.Translate("Probleme"));
        }
        finally
        {
            UiText.UseEnglish(false);
        }

        if (Install() is not { } root || Path.Combine(Path.GetDirectoryName(root)!, "cd-en") is not { } english || !Directory.Exists(english))
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(english, saves);
            // the English expansion spells this marker _TXTGeldmenuueberschrift_
            Assert.NotEqual("FINANZEN", ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTGeldmenueueberschrift_", 1, "FINANZEN"));
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            ui.Settings.Modern = true;
            ui.KeyDown(UiKey.BuildMenu);
            ui.Render();
        }
        finally
        {
            UiText.UseEnglish(false);
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void A_save_carries_a_picture_date_and_money_for_the_list()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            var file = ui.SaveGame("Vorschau");
            var known = ui.SaveSummaryOf(file);
            Assert.NotNull(known);
            var (summary, picture) = known.Value;
            Assert.Equal(ui.State!.Date, summary.Date);
            Assert.Equal(ui.State.Money, summary.Money);
            Assert.NotNull(picture);
            Assert.True(picture!.Width > 100 && picture.Height > 50);

            // the full save still loads
            ui.LoadGame(file);
            Assert.Equal(summary.Date, ui.State!.Date);

            ui.Settings.Modern = true;
            var window = ui.Open(() => new FileWindow(ui));
            window.Select(0);
            ui.Render();
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void Fast_forward_runs_until_the_next_news()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            ui.Settings.Modern = true;
            var start = ui.State!.Date;
            var news = ui.News.Count;
            Assert.Equal(UiKey.FastForward, KeyboardInput.Map(HostKey.Digit4, typing: false));
            foreach (var window in ui.Windows.Where(w => w.Modal).ToList())
            {
                ui.Close(window); // the scenario's introduction
            }

            ui.KeyDown(UiKey.FastForward);
            Assert.True(ui.FastForwarding);
            for (var i = 0; i < 5000 && ui.FastForwarding; i++)
            {
                ui.Update(1.0 / 60);
            }

            Assert.False(ui.FastForwarding);
            Assert.True(ui.State.Date > start.AddDays(1));
            Assert.True(ui.News.Count > news || ui.State.Date >= start.AddYears(1) || ui.Windows.Any(w => w.Modal));
            ui.Render();

            // pressed again it stops
            foreach (var window in ui.Windows.Where(w => w.Modal).ToList())
            {
                ui.Close(window);
            }

            ui.FastForward();
            ui.FastForward();
            Assert.False(ui.FastForwarding);
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void Saves_move_into_their_own_folder_for_the_sync()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(saves);
            File.WriteAllText(Path.Combine(saves, "Alt.ohsave"), "x");
            var ui = new GameUi(root, saves);
            Assert.True(File.Exists(Path.Combine(ui.GamesDirectory, "Alt.ohsave")));
            Assert.False(File.Exists(Path.Combine(saves, "Alt.ohsave")));

            ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
            ui.SaveSettings();
            var file = ui.SaveGame("Neu");
            Assert.Equal(ui.GamesDirectory, Path.GetDirectoryName(file));
            Assert.True(File.Exists(Path.Combine(saves, "settings.json")));
            Assert.All(Directory.GetFiles(ui.GamesDirectory), f => Assert.Equal(".ohsave", Path.GetExtension(f)));

            ui.Settings.Modern = true;
            var window = ui.Open(() => new SyncWindow(ui));
            Assert.True(window.WantsText);
            foreach (var c in "localhost")
            {
                window.Character(c);
            }

            Assert.Equal("localhost", window.Server);
            ui.Render();

            // paired, with a save changed on two devices
            var backend = new FakeSyncBackend();
            backend.Conflicting.Add("engines/openholidayisland/saves/Neu.ohsave");
            var paired = new GameUi(root, saves, backend);
            paired.Settings.Modern = true;
            paired.Sync.Pair("localhost", "Test");
            SaveSyncTests.Settle(paired.Sync);
            Assert.Single(paired.Sync.Conflicts);
            paired.Open(() => new SyncWindow(paired));
            paired.Render();
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void Statistics_compare_the_player_with_the_computer_players()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var saves = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var ui = new GameUi(root, saves);
            var scenario = ui.Installation.EnumerateScenarios().First(s => s.Contains("LUXUS", StringComparison.OrdinalIgnoreCase));
            ui.StartScenario(scenario);
            var state = ui.State!;
            for (var day = 0; day < 100; day++)
            {
                state.AdvanceDay();
            }

            Assert.True(state.History.Count >= 2);
            Assert.All(state.History, h => Assert.Equal(state.Opponents.Count, h.Opponents.Length));
            Assert.True(state.Opponents.Count >= 1);

            // the course of the rivals survives saving
            var file = ui.SaveGame("Statistik");
            ui.LoadGame(file);
            Assert.Equal(state.History[^1].Opponents, ui.State!.History[^1].Opponents);

            ui.Settings.Modern = true;
            var window = ui.Open(() => new StatisticsWindow(ui));
            var ranking = window.Ranking();
            Assert.Equal(ui.State.Opponents.Count + 1, ranking.Count);
            Assert.Single(ranking, r => r.Player);
            Assert.True(ranking.Zip(ranking.Skip(1)).All(p => p.First.Worth >= p.Second.Worth));
            foreach (var page in Enum.GetValues<StatisticsPage>())
            {
                window.Page = page;
                ui.Render();
            }
        }
        finally
        {
            if (Directory.Exists(saves))
            {
                Directory.Delete(saves, true);
            }
        }
    }

    [Fact]
    public void Fingers_drag_the_map_pinch_to_zoom_and_tap_buttons()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))) { TouchMode = true };
        ui.SetScreenSize(800, 600);
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        while (ui.Windows[^1] != ui.Main)
        {
            ui.Windows[^1].Close();
        }

        ui.Render();
        var touch = new TouchInput();
        var start = (ui.Main!.CenterX, ui.Main.CenterY);
        touch.Down(ui, 1, 400, 300);
        touch.Move(ui, 1, 380, 300);
        touch.Move(ui, 1, 300, 260);
        touch.Up(ui, 1, 300, 260);
        Assert.True(ui.Main.CenterX > start.CenterX, "a finger to the left moves the view to the right");
        Assert.True(ui.Main.CenterY > start.CenterY);

        touch.Down(ui, 1, 350, 300);
        touch.Down(ui, 2, 450, 300);
        touch.Move(ui, 1, 300, 300);
        touch.Move(ui, 2, 500, 300);
        touch.Up(ui, 1, 300, 300);
        touch.Up(ui, 2, 500, 300);
        ui.Main.SettleZoom();
        Assert.True(ui.Main.Zoom > 1);

        ui.Main.SelectTool(ToolKind.Road);
        touch.Down(ui, 3, 400, 300);
        touch.Update(ui, TouchInput.HoldSeconds + 0.1);
        touch.Up(ui, 3, 400, 300);
        Assert.Equal(ToolKind.Info, ui.Main.Tool); // holding acts like the right button
    }

    [Fact]
    public void A_tap_puts_a_building_down_and_only_its_button_builds_it()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))) { TouchMode = true };
        ui.SetScreenSize(960, 540);
        ui.StartScenario(ui.Installation.EnumerateScenarios()[0]);
        while (ui.Windows[^1] != ui.Main)
        {
            ui.Windows[^1].Close();
        }

        var main = ui.Main!;
        var state = ui.State!;
        var type = state.Rules.Buildings.OfType<BuildingInfo>().First(b => b.IsLodging && b.Cells == 1 && b.Price > 0).Type;
        main.SelectTool(ToolKind.Build, type);
        var touch = new TouchInput();
        var money = state.Money;
        UiRect? button = null;
        for (var x = 300; x <= 660 && button is null; x += 30)
        {
            for (var y = 150; y <= 400 && button is null; y += 25)
            {
                touch.Down(ui, 1, x, y);
                touch.Up(ui, 1, x, y);
                ui.Render();
                button = main.PendingBuildButton;
            }
        }

        Assert.NotNull(main.PendingBuild);
        Assert.Equal(money, state.Money); // a tap only puts it down
        var b = button!.Value;
        touch.Down(ui, 1, b.X + (b.Width / 2), b.Y + (b.Height / 2));
        touch.Up(ui, 1, b.X + (b.Width / 2), b.Y + (b.Height / 2));
        Assert.True(state.Money < money);
        Assert.Null(main.PendingBuild);
    }
}
