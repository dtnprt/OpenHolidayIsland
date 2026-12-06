using System.Globalization;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Ui;

/// <summary>
/// Drives <see cref="GameUi"/> without a window. Steps: size=WxH, screen=WxH[,PERCENT], film=lines|smooth|pixels, debug, scenario=PATH, move=X,Y, click=X,Y,
/// rclick=X,Y, drag=X0,Y0,X1,Y1, key=NAME, type=TEXT, days=N, wait=SECONDS, cell=ROW,COL (centre the map),
/// opacity=PERCENT, pixelscale=N (display pixels per unit), bench=N (time N frames),
/// panbench=N (time N scrolling frames), modern=0|1, toolbar=bottom|top|left|right, opponents (print the computer players),
/// news=N, load=FILE.ohsave, pass=SECONDS (run the game in frames), sabotage=KIND,ROW,COL, shot=FILE.png.
/// </summary>
internal static class UiScript
{
    public static void Run(string install, IEnumerable<string> steps)
    {
        var saves = Path.Combine(Path.GetTempPath(), "openholidayisland-ui-script", Guid.NewGuid().ToString("N"));
        var ui = new GameUi(install, saves);
        var sounds = new List<string>();
        ui.SoundRequested += sounds.Add;
        ui.Render();
        foreach (var step in steps)
        {
            var split = step.Split('=', 2);
            var value = split.Length > 1 ? split[1] : string.Empty;
            var n = value.Split(',', 'x')
                .Select(v => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : 0)
                .ToArray();
            switch (split[0])
            {
                case "size":
                    ui.SetScreenSize(n[0], n[1]);
                    break;
                case "scenario":
                    ui.StartScenario(value);
                    break;
                case "move":
                    ui.PointerMove(n[0], n[1]);
                    break;
                case "click":
                    ui.PointerDown(n[0], n[1], UiButton.Left);
                    ui.Render();
                    ui.PointerUp(n[0], n[1], UiButton.Left);
                    break;
                case "rclick":
                    ui.PointerDown(n[0], n[1], UiButton.Right);
                    ui.PointerUp(n[0], n[1], UiButton.Right);
                    break;
                case "drag":
                    ui.PointerDown(n[0], n[1], UiButton.Left);
                    ui.Render();
                    ui.PointerMove(n[2], n[3]);
                    ui.PointerUp(n[2], n[3], UiButton.Left);
                    break;
                case "bench":
                    for (var i = 0; i < n[0]; i++)
                    {
                        ui.Render();
                    }

                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    for (var i = 0; i < n[0]; i++)
                    {
                        ui.Render();
                    }

                    Console.WriteLine($"bench: {timer.Elapsed.TotalMilliseconds / Math.Max(1, n[0]):0.0} ms per frame");
                    break;
                case "panbench": // scrolls the map by a few pixels before every frame
                    for (var i = 0; i < n[0]; i++)
                    {
                        ui.Main!.Pan(7, 3);
                        ui.Render();
                    }

                    var panning = System.Diagnostics.Stopwatch.StartNew();
                    for (var i = 0; i < n[0]; i++)
                    {
                        ui.Main!.Pan(-7, -3);
                        ui.Render();
                    }

                    Console.WriteLine($"panbench at {ui.Main!.Zoom:0.##}: {panning.Elapsed.TotalMilliseconds / Math.Max(1, n[0]):0.0} ms per frame");
                    break;
                case "pixelscale":
                    ui.PixelScale = n[0];
                    break;
                case "screen": // screen=WIDTHxHEIGHT[,PERCENT]: a window of that many pixels, like the game sets it up
                    var view = OpenHolidayIsland.Core.Platform.ViewScaling.Fit(
                        n[0], n[1], null, n.Length > 2 ? n[2] / 100.0 : ui.Settings.UiScale, ui.Settings.Modern, ui.Settings.LinesPerSizeStep);
                    ui.PixelScale = view.Factor;
                    ui.ScaleChoices = OpenHolidayIsland.Core.Platform.ViewScaling.Choices(n[0], n[1]);
                    ui.SetScreenSize(view.Width, view.Height);
                    ui.MapEnlargement = OpenHolidayIsland.Core.Platform.ViewScaling.LargestWhole(n[0], n[1]) / view.Factor;
                    Console.WriteLine($"screen: factor {view.Factor}, {view.Width}x{view.Height} units");
                    break;
                case "film":
                    ui.Settings.Films = Enum.Parse<FilmFilter>(value, ignoreCase: true);
                    break;
                case "debug":
                    ui.ToggleDebug();
                    break;
                case "opacity":
                    ui.Settings.WindowOpacity = n[0] / 100.0;
                    break;
                case "toolbar":
                    ui.Settings.Toolbar = Enum.Parse<ToolbarSide>(value, ignoreCase: true);
                    break;
                case "modern":
                    ui.Settings.Modern = n[0] != 0;
                    break;
                case "key":
                    var key = Enum.Parse<UiKey>(value, ignoreCase: true);
                    ui.KeyDown(key);
                    ui.KeyUp(key);
                    break;
                case "type":
                    foreach (var ch in value)
                    {
                        ui.Character(ch);
                    }

                    break;
                case "days":
                    for (var i = 0; i < n[0]; i++)
                    {
                        ui.State?.AdvanceDay();
                    }

                    break;
                case "wait":
                    ui.Update(double.Parse(value, CultureInfo.InvariantCulture));
                    break;
                case "cell":
                    ui.Main?.CenterOn(n[0], n[1]);
                    break;
                case "build": // build=TYPE,ROW,COL: build at the nearest valid spot
                    var spot = (from radius in Enumerable.Range(0, 40)
                                from dr in Enumerable.Range(-radius, (2 * radius) + 1)
                                from dc in Enumerable.Range(-radius, (2 * radius) + 1)
                                let r = n[1] + dr
                                let c = n[2] + dc
                                where ui.State!.CanBuild(n[0], r, c) == OpenHolidayIsland.Core.Simulation.BuildResult.Ok
                                select (r, c)).First();
                    ui.State!.Build(n[0], spot.r, spot.c);
                    Console.WriteLine($"built {n[0]} at {spot.r},{spot.c}");
                    break;
                case "movie": // movie=FILE.avi,FRAME,OUT.png
                    var parts = value.Split(',');
                    using (var avi = ui.Installation.Files.OpenRead(parts[0]))
                    {
                        var movie = OpenHolidayIsland.Core.Media.AviMovie.Read(avi);
                        var decoder = new OpenHolidayIsland.Core.Media.CinepakDecoder(movie.Width, movie.Height);
                        var last = Math.Min(int.Parse(parts[1], CultureInfo.InvariantCulture), movie.Frames.Count - 1);
                        for (var i = 0; i <= last; i++)
                        {
                            decoder.Decode(movie.Frames[i].Span);
                        }

                        Console.WriteLine($"{movie.Width}x{movie.Height} {movie.FrameRate:0.##} fps, {movie.Frames.Count} frames, audio {movie.Audio?.Samples.Length} @ {movie.Audio?.SampleRate}");
                        PngEncoder.Save(parts[2], decoder.Frame);
                    }

                    break;
                case "island": // island=SHAPE,RELIEF,LAND,SEED[,OPPONENTS]
                    ui.StartIsland(new OpenHolidayIsland.Core.World.IslandOptions((OpenHolidayIsland.Core.World.IslandShape)n[0], n[1], n[2], n[3]), opponents: n.Length > 4 ? n[4] : 0);
                    break;
                case "zoom": // zoom=X,Y,STEPS
                    ui.Zoom(n[0], n[1], n[2]);
                    break;
                case "zoomout": // zoomout=X,Y,STEPS
                    ui.Zoom(n[0], n[1], -n[2]);
                    break;
                case "sideways": // sideways=X,Y,STEPS
                    ui.WheelSideways(n[0], n[1], n[2]);
                    break;
                case "highscores": // opens the high score table of the running game
                    ui.ShowHighscores();
                    break;
                case "endgame": // endgame=won|lost: the final account as at the end of the game
                    ui.ShowEndOfGame(value == "won");
                    break;
                case "auction": // auction=GROUP: the auction of a wonder (1 Easter Island, 13 Eiffel Tower, ...)
                    ui.ShowDebugAuction(n[0]);
                    break;
                case "intro":
                    ui.PlayIntro();
                    break;
                case "sabotage": // sabotage=KIND,ROW,COL
                    Console.WriteLine($"sabotage: {ui.State!.Sabotage((OpenHolidayIsland.Core.Simulation.SabotageKind)n[0], n[1], n[2])}");
                    break;
                case "load": // load=FILE.ohsave
                    ui.LoadGame(value);
                    break;
                case "pass": // pass=SECONDS: let the running game go on in frames
                    for (var i = 0; i < n[0] * 30; i++)
                    {
                        ui.Update(1.0 / 30);
                    }

                    break;
                case "roadmap": // roadmap=ROW,COL,SIZE: roads around a cell (tile of the block; slope shapes as letters)
                    if (n.Length == 2) // roadmap=X,Y: take the cell below a screen position
                    {
                        ui.PointerMove(n[0], n[1]);
                        var below = ui.Main!.HoverCell()!.Value;
                        n = [below.Row, below.Col, 6];
                        Console.WriteLine($"cell {n[0]},{n[1]}");
                    }

                    for (var r = n[0] - n[2]; r <= n[0] + n[2]; r++)
                    {
                        var line = Enumerable.Range(n[1] - n[2], (2 * n[2]) + 1).Select(c =>
                        {
                            var grids = ui.State!.Session.RuntimeGrids;
                            var shape = grids[3].GetValue(r, c);
                            var height = grids[0].GetValue(r, c);
                            return ui.State.IsRoad(r, c)
                                ? $"{(grids[1].GetValue(r, c) - 10) % 15,2}{(shape == 16 ? ' ' : (char)('a' + shape))}{height}"
                                : $" . {height}";
                        });
                        Console.WriteLine($"{r,3} {string.Join(' ', line)}");
                    }

                    break;
                case "opponents":
                    foreach (var o in ui.State?.Opponents ?? [])
                    {
                        Console.WriteLine($"owner {o.Owner}: money {o.Money}, loan {o.Loan}, worth {o.TotalWorth}, buildings {o.Buildings}, beds {o.Beds}{(o.Bankrupt ? ", bankrupt" : string.Empty)}");
                    }

                    break;
                case "news": // news=N: show the N-th newest news item on the television
                    foreach (var (item, i) in ui.News.Select((item, i) => (item, i)))
                    {
                        Console.WriteLine($"news {i}: group {item.Group} {item.Kind} offer {item.Offer}: {ui.NewsText(item)}");
                    }

                    if (n[0] < ui.News.Count)
                    {
                        ui.Open(() => new OpenHolidayIsland.Core.Ui.Windows.NewsWindow(ui)).Show(ui.News[n[0]]);
                    }

                    break;
                case "shot":
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var frame = ui.Render();
                    Console.WriteLine($"{value}: {clock.ElapsedMilliseconds} ms, money {ui.State?.Money}, date {ui.State?.Date}, message '{ui.Message}'");
                    PngEncoder.Save(value, frame);
                    break;
                default:
                    throw new ArgumentException($"Unknown step '{step}'.");
            }

            ui.Render();
        }

        Console.WriteLine("sounds: " + string.Join(' ', sounds));
    }
}
