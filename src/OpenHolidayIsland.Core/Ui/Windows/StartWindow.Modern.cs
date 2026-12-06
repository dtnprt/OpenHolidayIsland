using System.Globalization;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Ui.Windows;

internal enum StartPage
{
    Scenarios,
    Standard,
    Load,
}

/// <summary>
/// The modern start menu (not in the original): navigation on the left, scenario cards with island pictures,
/// a preview of the island of a standard game and the list of save games.
/// </summary>
public sealed partial class StartWindow
{
    private const int ContentWidth = 624;
    private const int ContentHeight = 474;
    private const int CardGap = 6;
    private const int PreviewWidth = 236;
    private const int PreviewHeight = 170;
    private const int SaveRows = 8;

    private readonly Dictionary<(int Index, double Scale), RgbaImage?> _thumbnails = [];
    private StartPage _page = StartPage.Scenarios;
    private int _seed = Environment.TickCount;
    private (IslandOptions Options, RgbaImage Image)? _preview;
    private int _save;
    private int _firstSave;

    public override void Wheel(int x, int y, int delta) => _firstSave = Math.Max(0, _firstSave - delta);

    private void Confirm()
    {
        if (_page == StartPage.Load)
        {
            LoadSelected();
        }
        else
        {
            Start();
        }
    }

    private void PaintModern(UiCanvas canvas)
    {
        var left = (Width - ContentWidth) / 2;
        var top = (Height - ContentHeight) / 2;
        var title = Ui.Assets.TextAfter("HAUPTSCH.TXT", "TextSpielname =", 1, "HOLIDAY ISLAND");
        title = CultureInfo.GetCultureInfo("de-DE").TextInfo.ToTitleCase(title.ToLowerInvariant());
        Type.Draw(canvas, title, left + 3, top + 2, Theme.Panel, FontFace.Display, alpha: 150);
        Type.Draw(canvas, title, left + 1, top, Theme.White, FontFace.Display);
        Type.Draw(canvas, "OpenHolidayIsland  ·  neue Engine für das Spiel von 1996", left + 3, top + 50, Theme.Text, FontFace.Small);

        var navigation = new UiRect(left, top + 78, 150, ContentHeight - 78);
        Shade(canvas, navigation);
        Navigate(canvas, navigation, 0, T(23, "Szenarien"), StartPage.Scenarios);
        Navigate(canvas, navigation, 1, "Freies Spiel", StartPage.Standard);
        Navigate(canvas, navigation, 2, "Spiel laden", StartPage.Load);
        ModernButton(canvas, new UiRect(navigation.X + 10, navigation.Bottom - 80, 130, 32), "Optionen", () => Ui.Toggle(() => new OptionsWindow(Ui)));
        ModernButton(canvas, new UiRect(navigation.X + 10, navigation.Bottom - 42, 130, 32), "Beenden", Close);

        var page = new UiRect(left + 160, top + 78, ContentWidth - 160, ContentHeight - 78);
        Shade(canvas, page);
        switch (_page)
        {
            case StartPage.Scenarios:
                PaintScenarioCards(canvas, page);
                PaintPlayer(canvas, page);
                break;
            case StartPage.Standard:
                PaintIslandSetup(canvas, page);
                PaintPlayer(canvas, page);
                break;
            default:
                PaintSaves(canvas, page);
                break;
        }
    }

    private void Shade(UiCanvas canvas, UiRect rect)
    {
        canvas.Shadow(rect, Theme.Radius, 18, 110);
        Glass(canvas, rect);
    }

    private void Navigate(UiCanvas canvas, UiRect navigation, int index, string label, StartPage target) =>
        ModernButton(
            canvas,
            new UiRect(navigation.X + 10, navigation.Y + 10 + (index * 40), 130, 34),
            label,
            () =>
            {
                _page = target;
                _scenarioPage = target == StartPage.Scenarios;
            },
            _page == target,
            flat: true);

    // Two rows of three cards for the base game, three rows of four with the expansion.
    private (int Columns, int Width, int Height) Cards => HasExpansion ? (4, 106, 72) : (3, 144, 102);

    private void PaintScenarioCards(UiCanvas canvas, UiRect page)
    {
        var (columns, width, height) = Cards;
        for (var i = 0; i < _scenarios.Count; i++)
        {
            var index = i;
            var definition = _scenarios[i].Definition;
            var card = new UiRect(page.X + 10 + (i % columns * (width + CardGap)), page.Y + 10 + (i / columns * (height + CardGap)), width, height);
            ModernButton(canvas, card, string.Empty, () => _scenario = index, _scenario == i);
            var picture = new UiRect(card.X + 4, card.Y + 4, width - 8, height - 28);
            if (Thumbnail(i, canvas.Scale) is { } image)
            {
                canvas.DrawSharp(image, picture.X, picture.Y);
            }
            else
            {
                canvas.Round(picture, 4, Theme.Panel);
            }

            if (definition.IsExpansion)
            {
                var badge = new UiRect(picture.Right - 33, picture.Y + 2, 31, 15);
                canvas.Round(badge, 4, Theme.Accent, 235);
                Type.Draw(canvas, "NEU", badge.X + (badge.Width / 2), badge.Y, Theme.White, FontFace.Small, TextAlign.Center);
            }

            var name = Title(definition).TrimEnd(':');
            Type.Draw(canvas, Type.Fit(name, width - 8, FontFace.Small), card.X + (width / 2), card.Bottom - 21, Theme.White, FontFace.Small, TextAlign.Center);
        }

        var selected = _scenarios[_scenario].Definition;
        var y = page.Y + 10 + ((_scenarios.Count + columns - 1) / columns * (height + CardGap)) + 4;
        foreach (var line in Type.Wrap(Description(selected), page.Width - 28).Take(3))
        {
            Type.Draw(canvas, line, page.X + 14, y, Theme.Text);
            y += 18;
        }

        Type.Draw(canvas, Facts(selected), page.X + 14, y + 2, Theme.Muted, FontFace.Small);
    }

    private static string Facts(ScenarioDefinition definition)
    {
        var end = definition.Kind == GoalKind.Survive ? "Spielende" : "Zeit bis";
        var opponents = definition.Opponents switch
        {
            0 => "keine Computergegner",
            1 => "1 Computergegner",
            var n => $"{n} Computergegner",
        };
        var hotels = definition.NoHotels ? "  ·  ohne Hotels" : string.Empty;
        return string.Create(CultureInfo.InvariantCulture, $"{end} Januar {definition.EndYear}  ·  {opponents}{hotels}");
    }

    private RgbaImage? Thumbnail(int index, double scale)
    {
        if (_thumbnails.TryGetValue((index, scale), out var cached))
        {
            return cached;
        }

        var (_, width, height) = Cards;
        RgbaImage? image = null;
        if (Exists(_scenarios[index].Path))
        {
            var session = Ui.LoadSession(Ui.Installation.RootPrefix + _scenarios[index].Path).Session;
            image = MapThumbnail.Render(session, UiCanvas.ToPixels(width - 8, scale), UiCanvas.ToPixels(height - 28, scale));
        }

        _thumbnails[(index, scale)] = image;
        return image;
    }

    private void PaintIslandSetup(UiCanvas canvas, UiRect page)
    {
        var preview = new UiRect(page.X + 12, page.Y + 12, PreviewWidth, PreviewHeight);
        canvas.DrawSharp(Preview(canvas.Scale), preview.X, preview.Y);
        canvas.Outline(preview, 2, Theme.White, 60);
        ModernButton(canvas, new UiRect(preview.X, preview.Bottom + 8, preview.Width, 30), "Neue Insel würfeln", () => _seed = unchecked((_seed * 1103515245) + 12345));

        var x = preview.Right + 14;
        var width = page.Right - x - 12;
        Type.Draw(canvas, T(5, "Inselform:").TrimEnd(':'), x, page.Y + 10, Theme.Muted, FontFace.Small);
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            ModernButton(canvas, new UiRect(x, page.Y + 30 + (i * 30), width, 26), T(6 + i, string.Empty), () => _shape = index, _shape == i);
        }

        Choice(canvas, x, page.Y + 128, width, T(9, "Relief:"), T(10, "flach"), T(11, "bergig"), 1);
        Choice(canvas, x, page.Y + 184, width, T(12, "Landmenge:"), T(13, "wenig"), T(14, "viel"), 2);
        Type.Draw(canvas, T(4, "Computergegner:").TrimEnd(':'), preview.X, page.Y + 235, Theme.Muted, FontFace.Small);
        ModernStepper(canvas, new UiRect(preview.Right - 100, page.Y + 230, 100, 24), GameUi.Number(_sliders[0]),
            step => _sliders[0] = Math.Clamp(_sliders[0] + step, 0, 7));

        var y = page.Y + 262;
        foreach (var line in Type.Wrap("Erzeugte Inseln ohne Flüsse; der Generator ist nicht der des Originals.", page.Width - 28, FontFace.Small).Take(2))
        {
            Type.Draw(canvas, line, page.X + 14, y, Theme.Muted, FontFace.Small);
            y += Type.LineHeight(FontFace.Small);
        }
    }

    private void Choice(UiCanvas canvas, int x, int y, int width, string label, string low, string high, int slider)
    {
        Type.Draw(canvas, label.TrimEnd(':'), x, y, Theme.Muted, FontFace.Small);
        string[] steps = [low, "mittel", high];
        var each = (width - 8) / 3;
        for (var i = 0; i < steps.Length; i++)
        {
            var value = i;
            ModernButton(canvas, new UiRect(x + (i * (each + 4)), y + 20, each, 26), steps[i], () => _sliders[slider] = value, _sliders[slider] == i);
        }
    }

    private RgbaImage Preview(double scale)
    {
        var options = Island(_seed);
        if (_preview is { } cached && cached.Options == options && cached.Image.Width == UiCanvas.ToPixels(PreviewWidth, scale))
        {
            return cached.Image;
        }

        var session = Ui.LoadSession(Ui.Installation.RootPrefix + "MAPS/TUTORIAL.MAP").Session;
        IslandGenerator.Generate(session.RuntimeGrids, options);
        var image = MapThumbnail.Render(session, UiCanvas.ToPixels(PreviewWidth, scale), UiCanvas.ToPixels(PreviewHeight, scale));
        _preview = (options, image);
        return image;
    }

    private void PaintPlayer(UiCanvas canvas, UiRect page)
    {
        var y = page.Bottom - 88;
        canvas.Round(new UiRect(page.X + 12, y - 8, page.Width - 24, 1), 0, Theme.White, 30);
        Type.Draw(canvas, T(18, "Name:").TrimEnd(':'), page.X + 14, y + 5, Theme.Muted, FontFace.Small);
        var field = new UiRect(page.X + 62, y, 180, 28);
        canvas.Round(field, Theme.SmallRadius, Theme.White, 22);
        canvas.Outline(field, Theme.SmallRadius, Theme.Accent, 200);
        var width = Type.Draw(canvas, Ui.PlayerName, field.X + 9, field.Y + 5, Theme.White);
        canvas.Round(new UiRect(field.X + 11 + width, field.Y + 6, 1, 16), 0, Theme.White, 200);

        for (var i = 0; i < 8; i++)
        {
            var index = i;
            var dot = new UiRect(page.X + 254 + (i * 24), y + 4, 20, 20);
            AddRegion(dot, () => Ui.PlayerColor = index, T(3, "Farbe:").TrimEnd(':'));
            if (Ui.PlayerColor == i)
            {
                canvas.Round(dot, 10, Theme.White);
            }

            canvas.Round(new UiRect(dot.X + 3, dot.Y + 3, 14, 14), 7, GameUi.PlayerRgb(i));
        }

        y += 40;
        string[] levels = [T(25, "leicht"), "mittel", T(26, "schwer")];
        for (var i = 0; i < levels.Length; i++)
        {
            var level = i;
            ModernButton(canvas, new UiRect(page.X + 12 + (i * 78), y, 74, 36), levels[i], () => _difficulty = level, _difficulty == i);
        }

        ModernButton(canvas, new UiRect(page.Right - 182, y, 170, 36), "Spiel starten", Start, tint: Theme.Accent);
    }

    private void PaintSaves(UiCanvas canvas, UiRect page)
    {
        Type.Draw(canvas, "Gespeicherte Spiele", page.X + 14, page.Y + 10, Theme.Text, FontFace.Title);
        var files = Ui.SaveFiles();
        if (files.Count == 0)
        {
            Type.Draw(canvas, "Es gibt noch keinen Spielstand.", page.X + 14, page.Y + 52, Theme.Muted);
            return;
        }

        _firstSave = Math.Clamp(_firstSave, 0, Math.Max(0, files.Count - SaveRows));
        _save = Math.Clamp(_save, 0, files.Count - 1);
        for (var i = 0; i < SaveRows && _firstSave + i < files.Count; i++)
        {
            var index = _firstSave + i;
            var row = new UiRect(page.X + 10, page.Y + 48 + (i * 35), page.Width - 20, 32);
            ModernButton(canvas, row, string.Empty, () => _save = index, _save == index, flat: true);
            var written = File.GetLastWriteTime(files[index]).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            Type.Draw(canvas, Type.Fit(Path.GetFileNameWithoutExtension(files[index]), row.Width - 160), row.X + 12, row.Y + 7, Theme.White);
            Type.Draw(canvas, written, row.Right - 12, row.Y + 8, Theme.Muted, FontFace.Small, TextAlign.Right);
        }

        ModernButton(canvas, new UiRect(page.Right - 182, page.Bottom - 48, 170, 36), "Laden", LoadSelected, tint: Theme.Accent);
    }

    private void LoadSelected()
    {
        var files = Ui.SaveFiles();
        if (_save >= 0 && _save < files.Count)
        {
            TryLoad(files[_save]);
        }
    }

    private void TryLoad(string file)
    {
        try
        {
            Ui.LoadGame(file);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Ui.Open(() => new MessageWindow(Ui)).Show("Laden fehlgeschlagen", ex.Message);
        }
    }
}
