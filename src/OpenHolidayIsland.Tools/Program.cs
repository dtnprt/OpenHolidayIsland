using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Media;
using OpenHolidayIsland.Core.World;

switch (args.Length > 0 ? args[0] : "")
{
    case "ui": // ui <install> <script...>  -- drive the game screen headlessly, see UiScript.cs
        UiScript.Run(args[1], args[2..]);
        break;
    case "testsave": // testsave <install> <savedir>  -- save games for trying out the game flow
        TestSave.Write(args[1], args[2]);
        break;
    case "bmp2png": // bmp2png <in.bmp> <out.png> [scale]
        {
            using var f = File.OpenRead(args[1]);
            var bmp = IndexedBitmapReader.Read(f);
            var scale = args.Length > 3 ? int.Parse(args[3]) : 1;
            var w = bmp.Header.Width; var h = bmp.Header.Height;
            var img = new RgbaImage(w * scale, h * scale);
            for (var y = 0; y < h * scale; y++)
                for (var x = 0; x < w * scale; x++)
                {
                    var c = bmp.Palette[bmp.GetPixelIndex(y / scale, x / scale)];
                    img.SetPixel(x, y, c.Red, c.Green, c.Blue, 255);
                }
            PngEncoder.Save(args[2], img);
            break;
        }
    case "grids": // grids <install> <scenario> <outdir>
        {
            var s = GameSession.Start(args[1], args[2]);
            Directory.CreateDirectory(args[3]);
            for (var g = 0; g < 9; g++)
            {
                var st = s.RuntimeGrids[g].Storage.Span;
                var hist = new SortedDictionary<int, int>();
                foreach (var b in st) hist[b] = hist.GetValueOrDefault(b) + 1;
                Console.WriteLine($"grid {g}: " + string.Join(' ', hist.Select(kv => $"{kv.Key}:{kv.Value}")));
                var img = new RgbaImage(251 * 2, 251 * 2);
                for (var y = 0; y < 502; y++)
                    for (var x = 0; x < 502; x++)
                    {
                        var v = st[(y / 2) * 251 + x / 2];
                        img.SetPixel(x, y, (byte)(v * 7), (byte)(v * 13), (byte)(v * 29), 255);
                    }
                PngEncoder.Save(Path.Combine(args[3], $"grid{g}.png"), img);
            }
            break;
        }
    case "render": // render <install> <scenario> <out.png> <row> <col> [w h]
        {
            var s = GameSession.Start(args[1], args[2]);
            var tables = GraphicsTables.Load(s.Installation);
            var atlases = new AtlasLibrary(s.Installation);
            var renderer = new IsoMapRenderer(s, tables, atlases);
            var (cr0, cc0) = args[4] == "auto" ? MapOverview.FindDensestCell(s) : (int.Parse(args[4]), int.Parse(args[5]));
            var (cx, cy) = IsoMapRenderer.CellToWorld(cr0, cc0);
            var w = args.Length > 6 ? int.Parse(args[6]) : 1280;
            var h = args.Length > 7 ? int.Parse(args[7]) : 720;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var img = renderer.Render(cx - (w / 2), cy - (h / 2), w, h);
            Console.WriteLine($"rendered in {sw.ElapsedMilliseconds} ms");
            PngEncoder.Save(args[3], img);
            break;
        }
    case "sprite": // sprite <install> <hauspos-index> <out.png> [scale]
        {
            var inst = OpenHolidayIsland.Core.Data.GameDataInstallation.Open(args[1]);
            var tables = GraphicsTables.Load(inst);
            var atlases = new AtlasLibrary(inst);
            var idx = int.Parse(args[2]);
            var sp = tables.BuildingSprites[idx];
            var type = tables.BuildingTypes.Last(t => t.FirstSprite <= idx);
            Console.WriteLine($"{sp} atlas {type.AtlasId} type {type}");
            PngEncoder.Save(args[3], atlases.GetSprite(type.AtlasId, sp));
            break;
        }
    case "ledger": // ledger <install> <scenario> <days>  -- the books of the current year after some days without intervention
        {
            var s = GameSession.Start(args[1], args[2]);
            var tables = GraphicsTables.Load(s.Installation);
            var rules = OpenHolidayIsland.Core.Simulation.GameRules.Load(s.Installation, tables, s.BuildingCatalog);
            var state = new OpenHolidayIsland.Core.Simulation.GameState(s, rules);
            for (var day = 0; day < int.Parse(args[3]); day++)
            {
                state.AdvanceDay();
            }

            Console.WriteLine($"{state.Date} money {state.Money} guests {state.Guests} loan {state.Loan}");
            foreach (var item in Enum.GetValues<OpenHolidayIsland.Core.Simulation.LedgerItem>())
            {
                Console.WriteLine($"  {item,-18} {state.CurrentYear[item]}");
            }

            var cellsByOwner = new int[9];
            for (var r = 1; r <= 249; r++)
            {
                for (var c = 1; c <= 249; c++)
                {
                    var type = s.RuntimeGrids[2].GetValue(r, c);
                    if (type is not (255 or 12) && s.RuntimeGrids[5].GetValue(r, c) is > 0 and < 9 and var owner)
                    {
                        cellsByOwner[owner]++;
                    }
                }
            }

            var seen = new HashSet<object>();
            var stats = new Dictionary<int, (int N, long Cap, long Vis, long Inc, long Cost, long OCap, long OInc, long OCost)>();
            for (var r = 1; r <= 249; r++)
            {
                for (var c = 1; c <= 249; c++)
                {
                    if (state.BuildingAt(r, c) is { } b && seen.Add(b))
                    {
                        stats.TryGetValue(b.Owner, out var t);
                        t.N++;
                        if (b.Info.IsLodging) { t.Cap += b.Info.Capacity; t.Vis += b.Visitors; t.Inc += b.LastIncome; t.Cost += b.LastCost; }
                        else { t.OCap += b.Info.Capacity; t.OInc += b.LastIncome; t.OCost += b.LastCost; }
                        stats[b.Owner] = t;
                    }
                }
            }

            foreach (var (owner, t) in stats.OrderBy(k => k.Key))
            {
                Console.WriteLine($"  owner {owner}: {t.N} buildings, lodging cap {t.Cap} visitors {t.Vis} income {t.Inc} cost {t.Cost}; others cap {t.OCap} income {t.OInc} cost {t.OCost}");
            }

            Console.WriteLine("  building cells by owner: " + string.Join(' ', cellsByOwner.Select((n, i) => $"{i}:{n}")));
            foreach (var o in state.Opponents)
            {
                Console.WriteLine($"  opponent {o.Owner}: money {o.Money} loan {o.Loan} buildings {o.Buildings} beds {o.Beds} bankrupt {o.Bankrupt}");
            }

            break;
        }
    case "cells": // cells <install> <scenario>  -- list interesting cells
        {
            var s = GameSession.Start(args[1], args[2]);
            var tables = GraphicsTables.Load(s.Installation);
            for (var r = 1; r <= 249; r++)
                for (var c = 1; c <= 249; c++)
                {
                    var g1 = s.RuntimeGrids[1].GetValue(r, c);
                    var g2 = s.RuntimeGrids[2].GetValue(r, c);
                    if (g2 != 255 && g2 != 12)
                        Console.WriteLine($"building r{r} c{c} type {g2} ({tables.BuildingTypes[g2].Name}) variant {s.RuntimeGrids[4].GetValue(r, c)} ground {g1}");
                    else if (g1 >= 10)
                        Console.WriteLine($"ground r{r} c{c} {g1}");
                }
            break;
        }
    case "play": // play <install> <scenario> <out.png>  -- smoke test of the simulation
        {
            var s = GameSession.Start(args[1], args[2]);
            var tables = GraphicsTables.Load(s.Installation);
            var rules = OpenHolidayIsland.Core.Simulation.GameRules.Load(s.Installation, tables, s.BuildingCatalog);
            foreach (var cat in rules.Menu)
            {
                Console.WriteLine($"{cat.Name}: " + string.Join(", ", cat.Types.Select(t => rules.Get(t) is { } i
                    ? $"{t} {i.Name} {i.Rows}x{i.Cols} {i.Price}DM {i.BuildDays}d{(i.IsLodging ? " bed" + i.Capacity : "")}" : $"{t}?")));
            }

            var state = new OpenHolidayIsland.Core.Simulation.GameState(s, rules);
            Console.WriteLine($"start {state.Date} {state.Money:N0} DM, buildings {state.CountBuildings().Values.Sum()}");
            var (cr, cc) = MapOverview.FindDensestCell(s);
            var built = 0;
            foreach (var type in new[] { 38, 2, 3, 9 })
            {
                for (var d = 0; d < 400 && built < 50; d++)
                {
                    var r = cr - 20 + (d % 40);
                    var c = cc - 20 + (d / 10);
                    if (state.CanBuild(type, r, c) == OpenHolidayIsland.Core.Simulation.BuildResult.Ok)
                    {
                        state.Build(type, r, c);
                        Console.WriteLine($"built {rules.Get(type)!.Name} at {r},{c}");
                        built++;
                        break;
                    }
                }
            }

            for (var day = 0; day < 400; day++)
            {
                state.AdvanceDay();
                if (state.Date.Day == 1 && state.LastReport is { } rep)
                    Console.WriteLine($"{rep.Month:yyyy-MM}: +{rep.Income:N0} -{rep.Costs:N0} beds {rep.Beds} guests {rep.Guests} -> {state.Money:N0} DM");
            }

            var renderer = new IsoMapRenderer(s, tables, new AtlasLibrary(s.Installation));
            var (wx, wy) = IsoMapRenderer.CellToWorld(cr, cc);
            PngEncoder.Save(args[3], renderer.Render(wx - 640, wy - 360, 1280, 720));
            break;
        }
    case "roads": // roads <install> <scenario>  -- which neighbours does each road tile connect to?
        {
            var s = GameSession.Start(args[1], args[2]);
            var g1 = s.RuntimeGrids[1];
            var stats = new SortedDictionary<int, Dictionary<string, int>>();
            bool Road(int r, int c) => r >= 1 && c >= 1 && r <= 249 && c <= 249 && g1.GetValue(r, c) is >= 10 and <= 54;
            for (var r = 1; r <= 249; r++)
                for (var c = 1; c <= 249; c++)
                {
                    int v = g1.GetValue(r, c);
                    if (v < 10 || v > 54) continue;
                    // directions in grid terms: row-1, row+1, col-1, col+1
                    var key = (Road(r - 1, c) ? "R-" : "") + (Road(r + 1, c) ? "R+" : "") + (Road(r, c - 1) ? "C-" : "") + (Road(r, c + 1) ? "C+" : "");
                    var shape = s.RuntimeGrids[3].GetValue(r, c);
                    key += $" shape{shape}";
                    if (!stats.TryGetValue(v - 10, out var d)) stats[v - 10] = d = new();
                    d[key] = d.GetValueOrDefault(key) + 1;
                }
            foreach (var (idx, d) in stats)
                Console.WriteLine($"idx {idx}: " + string.Join("; ", d.OrderByDescending(x => x.Value).Take(4).Select(x => $"{x.Key} x{x.Value}")));
            break;
        }
    case "roadcheck": // roadcheck <install> <scenario>
        {
            var s = GameSession.Start(args[1], args[2]);
            var tables = GraphicsTables.Load(s.Installation);
            var st = new OpenHolidayIsland.Core.Simulation.GameState(s, OpenHolidayIsland.Core.Simulation.GameRules.Load(s.Installation, tables, s.BuildingCatalog));
            int ok = 0, bad = 0;
            for (var r = 1; r <= 249; r++)
                for (var c = 1; c <= 249; c++)
                    if (st.IsRoad(r, c))
                    {
                        if (st.ExpectedRoadValue(r, c) == s.RuntimeGrids[1].GetValue(r, c)) ok++;
                        else { bad++; if (bad <= 5) Console.WriteLine($"mismatch r{r} c{c}: actual {s.RuntimeGrids[1].GetValue(r, c)} expected {st.ExpectedRoadValue(r, c)}"); }
                    }
            Console.WriteLine($"{args[2]}: {ok} ok, {bad} mismatches");
            break;
        }
    case "crop": // crop <bmp> <out.png> <x> <y> <w> <h> <scale>
        {
            using var f = File.OpenRead(args[1]);
            var bmp = IndexedBitmapReader.Read(f);
            int cx = int.Parse(args[3]), cy = int.Parse(args[4]), cw = int.Parse(args[5]), ch = int.Parse(args[6]), sc = int.Parse(args[7]);
            var img = new RgbaImage(cw * sc, ch * sc);
            for (var y = 0; y < ch * sc; y++)
                for (var x = 0; x < cw * sc; x++)
                {
                    var c = bmp.Palette[bmp.GetPixelIndex(cy + (y / sc), cx + (x / sc))];
                    img.SetPixel(x, y, c.Red, c.Green, c.Blue, 255);
                }
            PngEncoder.Save(args[2], img);
            break;
        }
    case "findcolor": // findcolor <bmp> <r> <g> <b> <tolerance>  -- bounding boxes of 64x64 blocks containing the colour
        {
            using var f = File.OpenRead(args[1]);
            var bmp = IndexedBitmapReader.Read(f);
            int tr = int.Parse(args[2]), tg = int.Parse(args[3]), tb = int.Parse(args[4]), tol = int.Parse(args[5]);
            var hits = new SortedDictionary<(int, int), int>();
            for (var y = 0; y < bmp.Header.Height; y++)
                for (var x = 0; x < bmp.Header.Width; x++)
                {
                    var c = bmp.Palette[bmp.GetPixelIndex(y, x)];
                    if (Math.Abs(c.Red - tr) <= tol && Math.Abs(c.Green - tg) <= tol && Math.Abs(c.Blue - tb) <= tol)
                        hits[(y / 32 * 32, x / 62 * 62)] = hits.GetValueOrDefault((y / 32 * 32, x / 62 * 62)) + 1;
                }
            foreach (var ((y, x), n) in hits.Where(h => h.Value > 20)) Console.WriteLine($"block y={y} x={x}: {n} px");
            break;
        }
    case "cell": // cell <install> <scenario> <row> <col>
        {
            var s = GameSession.Start(args[1], args[2]);
            int r = int.Parse(args[3]), c = int.Parse(args[4]);
            for (var g = 0; g < 9; g++)
                Console.Write($"g{g}={s.RuntimeGrids[g].GetValue(r, c)} ");
            Console.WriteLine();
            var tables = GraphicsTables.Load(s.Installation);
            int shape = s.RuntimeGrids[3].GetValue(r, c), ground = s.RuntimeGrids[1].GetValue(r, c);
            var idx = (GraphicsTables.GroundGroup(ground) * 19) + shape;
            var range = tables.GroundRanges[idx];
            Console.WriteLine($"ground range {range} -> {tables.GroundSprites[range.First]}");
            break;
        }
    case "renderx": // renderx <install> <scenario> <out.png> <row> <col> <w> <h> <layer> <r> <c> <value>  -- render after overriding one cell
        {
            var s = GameSession.Start(args[1], args[2]);
            s.RuntimeGrids[int.Parse(args[8])].SetValue(int.Parse(args[9]), int.Parse(args[10]), byte.Parse(args[11]));
            var tables = GraphicsTables.Load(s.Installation);
            var renderer = new IsoMapRenderer(s, tables, new AtlasLibrary(s.Installation));
            var (cx, cy) = IsoMapRenderer.CellToWorld(int.Parse(args[4]), int.Parse(args[5]));
            int w = int.Parse(args[6]), h = int.Parse(args[7]);
            var small = renderer.Render(cx - (w / 2), cy - (h / 2), w, h);
            var sc = args.Length > 12 ? int.Parse(args[12]) : 1;
            var big = new RgbaImage(w * sc, h * sc);
            for (var yy = 0; yy < h * sc; yy++)
                for (var xx = 0; xx < w * sc; xx++)
                {
                    var o = (((yy / sc) * w) + (xx / sc)) * 4;
                    big.SetPixel(xx, yy, small.Pixels[o], small.Pixels[o + 1], small.Pixels[o + 2], 255);
                }
            PngEncoder.Save(args[3], big);
            break;
        }
    case "ascii": // ascii <install> <hauspos-index>  -- alpha/black map of a sprite
        {
            var inst = GameDataInstallation.Open(args[1]);
            var tables = GraphicsTables.Load(inst);
            var atlases = new AtlasLibrary(inst);
            var idx = int.Parse(args[2]);
            var type = tables.BuildingTypes.Last(t => t.FirstSprite <= idx);
            var img = atlases.GetSprite(type.AtlasId, tables.BuildingSprites[idx]);
            for (var y = 0; y < img.Height; y++)
            {
                var line = new System.Text.StringBuilder();
                for (var x = 0; x < img.Width; x++)
                {
                    var o = ((y * img.Width) + x) * 4;
                    line.Append(img.Pixels[o + 3] == 0 ? '.' : (img.Pixels[o] + img.Pixels[o + 1] + img.Pixels[o + 2] < 24 ? '#' : 'o'));
                }
                Console.WriteLine(line);
            }
            break;
        }
    case "probe": // probe <install> <scenario> <row> <col> <dx> <dy>  -- which sprites cover a world point near a cell
        {
            var s = GameSession.Start(args[1], args[2]);
            var tables = GraphicsTables.Load(s.Installation);
            var renderer = new IsoMapRenderer(s, tables, new AtlasLibrary(s.Installation));
            var (wx, wy) = IsoMapRenderer.CellToWorld(int.Parse(args[3]), int.Parse(args[4]));
            int px = wx + int.Parse(args[5]), py = wy + int.Parse(args[6]);
            foreach (var item in renderer.Collect(px - 40, py - 40, 80, 80))
            {
                var lx = px - item.X; var ly = py - item.Y;
                if (lx < 0 || ly < 0 || lx >= item.Image.Width || ly >= item.Image.Height) continue;
                var o = ((ly * item.Image.Width) + lx) * 4;
                if (item.Image.Pixels[o + 3] == 0) continue;
                Console.WriteLine($"item at {item.X - wx},{item.Y - wy} size {item.Image.Width}x{item.Image.Height} pixel {item.Image.Pixels[o]},{item.Image.Pixels[o + 1]},{item.Image.Pixels[o + 2]}");
            }
            break;
        }
    case "blackscan": // blackscan <install> <scenario> <row> <col>  -- find sprites that put pure black pixels on screen
        {
            var s = GameSession.Start(args[1], args[2]);
            var tables = GraphicsTables.Load(s.Installation);
            var renderer = new IsoMapRenderer(s, tables, new AtlasLibrary(s.Installation));
            var (wx, wy) = IsoMapRenderer.CellToWorld(int.Parse(args[3]), int.Parse(args[4]));
            var items = renderer.Collect(wx - 100, wy - 80, 200, 160);
            var found = new Dictionary<string, int>();
            for (var y = wy - 80; y < wy + 80; y++)
                for (var x = wx - 100; x < wx + 100; x++)
                {
                    DrawItem? top = null; (int, int, int) col = default;
                    foreach (var it in items)
                    {
                        var lx = x - it.X; var ly = y - it.Y;
                        if (lx < 0 || ly < 0 || lx >= it.Image.Width || ly >= it.Image.Height) continue;
                        var o = ((ly * it.Image.Width) + lx) * 4;
                        if (it.Image.Pixels[o + 3] == 0) continue;
                        top = it; col = (it.Image.Pixels[o], it.Image.Pixels[o + 1], it.Image.Pixels[o + 2]);
                    }
                    if (top is { } t && col == (0, 0, 0))
                    {
                        var key = $"item rel ({t.X - wx},{t.Y - wy}) size {t.Image.Width}x{t.Image.Height}";
                        found[key] = found.GetValueOrDefault(key) + 1;
                    }
                }
            foreach (var (k, v) in found) Console.WriteLine($"{k}: {v} black px");
            break;
        }
    case "iso": // iso <image> [list | extract <outdir>]  -- read files out of .iso/.bin/.mdf disc images
        {
            using var disc = OpenHolidayIsland.Core.Data.Iso9660Image.Open(args[1]);
            var all = disc.EnumerateFiles();
            if (args.Length > 3 && args[2] == "extract")
            {
                var outDir = Path.GetFullPath(args[3]);
                foreach (var file in all)
                {
                    var target = Path.GetFullPath(Path.Combine(outDir, file.Path));
                    if (!target.StartsWith(outDir, StringComparison.OrdinalIgnoreCase)) continue; // never write outside outdir
                    disc.Extract(file, target);
                }

                Console.WriteLine($"extracted {all.Count} files to {outDir}");
            }
            else
            {
                foreach (var file in all.Take(args.Length > 3 ? int.Parse(args[3]) : 60)) Console.WriteLine($"{file.Length,10}  {file.Path}");
                Console.WriteLine($"{all.Count} files, {all.Sum(f => f.Length):N0} bytes");
            }
            break;
        }
    case "harborcheck": // harborcheck <install> <scenario...>  -- do the harbour rules accept the harbours of the original maps?
        {
            foreach (var scen in args.Skip(2))
            {
                var s = GameSession.Start(args[1], scen);
                var tables = GraphicsTables.Load(s.Installation);
                var st = new OpenHolidayIsland.Core.Simulation.GameState(s, OpenHolidayIsland.Core.Simulation.GameRules.Load(s.Installation, tables, s.BuildingCatalog));
                int ok = 0, bad = 0;
                for (var r = 1; r <= 249; r++)
                    for (var c = 1; c <= 249; c++)
                    {
                        int t = s.RuntimeGrids[2].GetValue(r, c);
                        var info = st.Rules.Get(t);
                        if (info is null || info.HarborDirection < 0) continue;
                        if (s.RuntimeGrids[4].GetValue(r, c) % info.Cells != 0) continue;
                        for (var dr = 0; dr < info.Rows; dr++) for (var dc = 0; dc < info.Cols; dc++) s.RuntimeGrids[2].SetValue(r + dr, c + dc, 255);
                        var res = st.CanBuild(t, r, c);
                        if (res == OpenHolidayIsland.Core.Simulation.BuildResult.Ok) ok++; else { bad++; Console.WriteLine($"  {scen} {info.Name} at {r},{c}: {res}"); }
                    }
                Console.WriteLine($"{scen}: harbours ok {ok}, rejected {bad}");
            }
            break;
        }
    case "ds": // ds <exe> <hexoff> <len>  -- dump bytes/words from the NE automatic data segment
        {
            var b = File.ReadAllBytes(args[1]);
            const int ne = 0x100;
            int segCount = BitConverter.ToUInt16(b, ne + 0x1c);
            int segTab = ne + BitConverter.ToUInt16(b, ne + 0x22);
            int shift = BitConverter.ToUInt16(b, ne + 0x32);
            int auto = BitConverter.ToUInt16(b, ne + 0x0e);
            Console.WriteLine($"segs {segCount} autods {auto}");
            var segNo = args.Length > 4 ? int.Parse(args[4]) : auto; var ds = segTab + ((segNo - 1) * 8);
            long dsOff = (long)BitConverter.ToUInt16(b, ds) << shift;
            var o = Convert.ToInt32(args[2], 16);
            var n = int.Parse(args[3]);
            for (var i = 0; i < n; i++) Console.Write($"{b[dsOff + o + i]:X2} ");
            Console.WriteLine();
            for (var i = 0; i + 1 < n; i += 2) Console.Write($"{BitConverter.ToInt16(b, (int)(dsOff + o + i))} ");
            Console.WriteLine();
            break;
        }
    default:
        Console.WriteLine("commands: bmp2png grids");
        return 1;
}
return 0;
