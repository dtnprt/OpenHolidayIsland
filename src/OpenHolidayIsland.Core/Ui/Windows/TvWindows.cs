using OpenHolidayIsland.Core.Media;
using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>Plays an original film frame by frame in step with the game loop.</summary>
internal sealed class MoviePlayer
{
    private readonly AviMovie _movie;
    private readonly CinepakDecoder _decoder;
    private double _time;
    private int _decoded;

    public MoviePlayer(AviMovie movie)
    {
        _movie = movie;
        _decoder = new CinepakDecoder(movie.Width, movie.Height);
        Advance(0);
    }

    public Graphics.RgbaImage Frame => _decoder.Frame;

    public PcmAudio? Audio => _movie.Audio;

    public bool Finished => _time >= _movie.Duration;

    /// <summary>Returns true if the picture changed.</summary>
    public bool Advance(double seconds)
    {
        _time += seconds;
        var wanted = Math.Min(_movie.Frames.Count, (int)(_time * _movie.FrameRate) + 1);
        var changed = false;
        while (_decoded < wanted)
        {
            _decoder.Decode(_movie.Frames[_decoded++].Span);
            changed = true;
        }

        return changed;
    }

    /// <summary>The film FILMHI/{name}, or null if it is missing or cannot be decoded.</summary>
    public static MoviePlayer? Open(GameUi ui, string name)
    {
        var path = $"{ui.Installation.RootPrefix}FILMHI/{name}";
        if (!ui.Installation.Files.TryOpenRead(path, out var stream) || stream is null)
        {
            return null;
        }

        try
        {
            using (stream)
            {
                return new MoviePlayer(AviMovie.Read(stream));
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            ui.ShowMessage($"{name}: {ex.Message}");
            return null;
        }
    }
}

/// <summary>A film on the whole screen (the opening film); any click or key ends it.</summary>
public sealed class MovieWindow : UiWindow
{
    private MoviePlayer? _player;

    public MovieWindow(GameUi ui)
        : base(ui)
    {
        Placed = true;
    }

    public override int Width => Ui.Width;

    public override int Height => Ui.Height;

    public override bool CoversScreen => true;

    public override bool Modal => true;

    public override bool Floating => false;

    /// <summary>Called once when the film is over or broken off.</summary>
    public Action? Ended { get; set; }

    public bool Play(string name)
    {
        _player = MoviePlayer.Open(Ui, name);
        if (_player is not null)
        {
            Ui.PlayMovieAudio(_player.Audio);
        }

        return _player is not null;
    }

    public override void Update(double seconds)
    {
        if (_player is null)
        {
            return;
        }

        if (_player.Advance(seconds))
        {
            Ui.Invalidate();
        }

        if (_player.Finished)
        {
            Close();
        }
    }

    public override bool Key(UiKey key)
    {
        Close();
        return true;
    }

    public override void Close()
    {
        _player = null;
        Ui.PlayMovieAudio(null);
        base.Close();
        var ended = Ended;
        Ended = null;
        ended?.Invoke();
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        canvas.Fill(0, 0, Width, Height, new UiColor(0, 0, 0));
        if (_player is { Frame: var frame })
        {
            if (Modern)
            {
                // as large as the screen allows
                var fit = Math.Min((double)Width / frame.Width, (double)Height / frame.Height);
                var width = (int)Math.Round(frame.Width * fit);
                var height = (int)Math.Round(frame.Height * fit);
                canvas.DrawFilm(frame, new UiRect((Width - width) / 2, (Height - height) / 2, width, height), Ui.Settings.Films, Ui.Settings);
            }
            else
            {
                canvas.Draw(frame, (Width - frame.Width) / 2, (Height - frame.Height) / 2);
            }
        }

        AddRegion(new UiRect(0, 0, Width, Height), Close, sound: null);
    }
}

/// <summary>
/// The television: news with the picture (FILENAME.DAT) or film (FILMNAME.DAT) of their message group, and
/// the offers of auctions and contests. Pictures are shown in the studio of TVBILD.BMP (FUN_1048_087f: picture
/// at 54,72, date centred at 192,38 in 135, text at 24,214 in 305); films bring their own television frame.
/// </summary>
public sealed partial class NewsWindow : UiWindow
{
    private const int StudioWidth = 352;
    private const int StudioHeight = 319;
    private const int FilmX = 8;
    private const int FilmY = 5;
    private const int PictureX = 54;
    private const int PictureY = 72;
    private const int PictureSize = 125;

    // FILENAME.DAT names some pictures with a leading X that exist under no such name; the matching files are
    // chosen by their names (not verified against the original).
    private static readonly Dictionary<string, string> PictureStandIns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Xpiranh"] = "PIRANIA",
        ["Xstrkapu"] = "STRKAPUT",
        ["XsabauGW"] = "SABAUGW",
        ["XsarufGW"] = "SARUFGW",
        ["Xsageldw"] = "SAGELDWE",
    };

    // The speaker's face (TVANIM.BMP, 1048:1c41): mouths of 40x16 in the upper row, eyes of 40x20 below.
    private const int FaceWidth = 40;
    private const int MouthX = 242;
    private const int MouthY = 117;
    private const int MouthHeight = 16;
    private const int MouthCount = 5;
    private const int EyesX = 243;
    private const int EyesY = 91;
    private const int EyesHeight = 20;

    // The interval of the original's timer is not known.
    private const double FaceTick = 0.12;

    private readonly Random _face = new();
    private double _faceClock;
    private int _mouth;
    private int _eyes;
    private double _untilSpeech; // the jingle plays first
    private double _talking;

    // The view before the eye showed the place (the original keeps the view of the moment the news came, +0x118).
    private (double X, double Y)? _viewBefore;

    private NewsItem? _item;
    private MoviePlayer? _player;
    private int _index;
    private bool _answered;

    public NewsWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : StudioWidth;

    public override int Height => Modern ? ModernHeight : 16 + StudioHeight;

    public override bool Modal => true;

    public NewsItem? Item => _item;

    /// <summary>Shows a news item; a new offer can be answered once.</summary>
    public void Show(NewsItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _item = item;
        _index = Math.Max(0, Ui.News.IndexOf(item));
        _answered = false;
        StartFilm();
        Ui.PlaySound("NEWSKURZ");
        _talking = 0;
        _untilSpeech = Ui.Settings.Sounds ? Ui.SoundSeconds("NEWSKURZ") : 0;
        if (_player is not null)
        {
            _untilSpeech = -1; // a film speaks for itself
        }

        Ui.Invalidate();
    }

    public override void Update(double seconds)
    {
        if (_player is { Finished: false } && _player.Advance(seconds))
        {
            Ui.Invalidate();
        }

        if (_untilSpeech >= 0 && (_untilSpeech -= seconds) < 0 && _item is not null && _player is null)
        {
            _talking = Ui.SpeakNews(_item);
        }

        _talking = Math.Max(0, _talking - seconds);
        AnimateFace(seconds);
    }

    // 1048:1c41: while the speech plays the mouth takes one of five shapes at random, else it is closed; now and
    // then (1 in 20) the eyes blink with one of three pictures.
    private void AnimateFace(double seconds)
    {
        if (!Ui.Settings.Animations || _player is not null)
        {
            return;
        }

        _faceClock += seconds;
        if (_faceClock < FaceTick)
        {
            return;
        }

        _faceClock %= FaceTick;
        var (mouth, eyes) = (_talking > 0 ? _face.Next(MouthCount) : 0, _face.Next(20) == 1 ? _face.Next(3) + 1 : 0);
        if ((mouth, eyes) != (_mouth, _eyes))
        {
            (_mouth, _eyes) = (mouth, eyes);
            Ui.Invalidate();
        }
    }

    public override void Close()
    {
        Dismiss();
        _player = null;
        _item = null;
        Ui.PlayMovieAudio(null);
        base.Close();
    }

    // 1048:26f6: Escape and space switch off, the arrows go through the news, Enter is the eye.
    public override bool Key(UiKey key)
    {
        switch (key)
        {
            case UiKey.Left:
                Browse(1);
                break;
            case UiKey.Right:
                Browse(-1);
                break;
            case UiKey.Enter when _item?.Place is not null:
                ShowPlace();
                break;
            case UiKey.Escape or UiKey.Space or UiKey.Enter:
                Close();
                break;
        }

        return true;
    }

    /// <summary>Whether the eye has moved the map to the place of the news.</summary>
    public bool ShowingPlace => _viewBefore is not null;

    /// <summary>The eye: the map goes to the place of the news, pressed again back (1048:27a0).</summary>
    public void ShowPlace()
    {
        if (Ui.Main is not { } main)
        {
            return;
        }

        if (_viewBefore is { } before)
        {
            main.SetCenter(before.X, before.Y);
            _viewBefore = null;
        }
        else if (_item?.Place is { } place)
        {
            _viewBefore = (main.CenterX, main.CenterY);
            main.CenterOn(place.Row, place.Col);
        }

        Ui.PlaySound("BUTTLO8B");
        Ui.Invalidate();
    }

    private void StartFilm()
    {
        _player = null;
        Ui.PlayMovieAudio(null);
        if (_item is null || !Ui.Settings.Animations)
        {
            return;
        }

        var film = Ui.Assets.DataLine("FILMNAME.DAT", _item.Group).Replace(" ", string.Empty, StringComparison.Ordinal);
        if (film.EndsWith(".avi", StringComparison.OrdinalIgnoreCase))
        {
            _player = MoviePlayer.Open(Ui, film);
            if (_player is not null)
            {
                Ui.PlayMovieAudio(_player.Audio);
            }
        }
    }

    private void Browse(int delta)
    {
        if (Ui.News.Count == 0)
        {
            return;
        }

        Dismiss();
        _viewBefore = null; // the original only switches the eye off; the map stays where it is
        _index = Math.Clamp(_index + delta, 0, Ui.News.Count - 1);
        _item = Ui.News[_index];
        _answered = true; // old offers have expired
        StartFilm();
        _untilSpeech = _player is null && _talking <= 0 ? 0 : -1;
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (_item is null && Ui.News.Count > 0)
        {
            _item = Ui.News[Math.Clamp(_index, 0, Ui.News.Count - 1)];
            _answered = true;
        }

        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image("TVLEIS"), 0, 0, Width, 16, 0, 0);
        TitleBar(canvas, "NACHRICHTEN");
        var set = canvas.Sub(0, 16, Width, StudioHeight);
        PaintStudio(set, StudioHeight);
        if (_player is not null)
        {
            set.Draw(_player.Frame, FilmX, FilmY);
        }
        else if (_item is not null)
        {
            Ui.Font.DrawCentered(set, Ui.FormatDate(_item.Date), 192, 192 + 134, 38, FontColor.Shadow);
        }

        // the story on the desk of the speaker; below a film it has no place of its own
        var text = _item is null ? "Keine Nachrichten." : Ui.NewsText(_item);
        var y = 214;
        if (_player is null)
        {
            foreach (var line in TextLayout.Wrap(Ui.Font, text, 305).Take(3))
            {
                Ui.Font.DrawCentered(set, line, 24, 24 + 304, y, FontColor.White);
                y += 14;
            }
        }

        // the buttons of the set: the eye (show the place), older, newer, switch off
        if (_item?.Place is not null)
        {
            AddRegion(new UiRect(107, 16 + 277, 33, 33), ShowPlace, _viewBefore is null ? "Ort zeigen" : "Zurück");
        }

        AddRegion(new UiRect(143, 16 + 277, 33, 33), () => Browse(1), "Ältere Nachricht");
        AddRegion(new UiRect(179, 16 + 277, 33, 33), () => Browse(-1), "Neuere Nachricht");
        AddRegion(new UiRect(215, 16 + 277, 33, 33), Close, "Ausschalten");

        // offers (not original here: the buttons sit on the loudspeakers)
        if (_item is { } offer && Invites(offer))
        {
            Push(canvas, 14, 16 + 277, "Zur Auktion", Attend);
            Push(canvas, 254, 16 + 277, "Verzichten", Close);
            Ui.Font.DrawCentered(canvas, Ui.Money(offer.Cost), 14, 14 + 83, 16 + 299, FontColor.Yellow);
        }
    }

    /// <summary>The studio with the speaker and the picture of the news, cut off after the given height.</summary>
    private void PaintStudio(UiCanvas canvas, int height)
    {
        canvas.DrawPart(Ui.Assets.Image("TVBILD"), 0, 0, StudioWidth, height, 0, 0);
        var face = Ui.Assets.Image("TVANIM");
        canvas.DrawPart(face, _mouth * FaceWidth, 0, FaceWidth, Math.Min(MouthHeight, height - MouthY), MouthX, MouthY);
        canvas.DrawPart(face, _eyes * FaceWidth, MouthHeight, FaceWidth, Math.Min(EyesHeight, height - EyesY), EyesX, EyesY);
        if (_player is null && _item is not null && Picture(Ui, _item.Group) is { } picture)
        {
            canvas.DrawPart(picture, 0, 0, PictureSize, PictureSize, PictureX, PictureY);
        }
    }

    /// <summary>Whether this item opened the auction still waiting for the player.</summary>
    private bool Invites(NewsItem item) => !_answered && item.Offer == NewsOffer.Auction && Ui.State?.PendingAuction?.News == item;

    private void Attend()
    {
        if (Ui.State?.PendingAuction is not { } auction)
        {
            return;
        }

        _answered = true;
        Close();
        Ui.Open(() => new AuctionWindow(Ui)).Show(auction);
    }

    /// <summary>Switching off without going to the auction leaves it to the others.</summary>
    private void Dismiss()
    {
        if (_item is { } item && Invites(item))
        {
            Ui.State!.LeaveAuction();
        }
    }

    private void Push(UiCanvas canvas, int x, int y, string label, Action click)
    {
        var rect = new UiRect(x, y, 84, 19);
        AddRegion(rect, click);
        canvas.DrawPart(Ui.Assets.Image(IsDown(rect) ? "IBBUTPRE" : "IBBUTTON"), 0, 0, rect.Width, rect.Height, x, y);
        Ui.Font.DrawCentered(canvas, label, rect.X, rect.Right - 1, y + 3);
    }

    /// <summary>The still picture of a news group (FILENAME.DAT), if there is one.</summary>
    internal static Graphics.RgbaImage? Picture(GameUi ui, int group)
    {
        var name = ui.Assets.DataLine("FILENAME.DAT", group).Replace(" ", string.Empty, StringComparison.Ordinal);
        if (name.Length <= 4)
        {
            return null;
        }

        var picture = Path.GetFileNameWithoutExtension(name);
        try
        {
            return ui.Assets.Image(PictureStandIns.GetValueOrDefault(picture, picture));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            return null;
        }
    }
}
