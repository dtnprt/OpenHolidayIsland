using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Platform;
using SDL;
using static SDL.SDL3;

namespace OpenHolidayIsland.App;

/// <summary>
/// Without game data the player can choose an image of the game's CD here: a question, the system's file dialog
/// and a window with the progress of <see cref="DiscImport"/>. Not original.
/// </summary>
internal static unsafe class SdlSetup
{
    private const int ChooseButton = 1;
    private const int QuitButton = 0;

    private static string? _picked;
    private static bool _answered;

    /// <summary>The installation set up by the player, or null if they quit.</summary>
    public static string? Offer(string reason)
    {
        if (OperatingSystem.IsAndroid())
        {
            return OfferFromFolder(reason);
        }

        while (true)
        {
            if (Ask(reason + "\n\nDas Spiel kann seine Daten aus einem Abbild der CD (.iso, .bin, .cue, .mdf) einrichten.") != ChooseButton)
            {
                return null;
            }

            if (PickImage() is not { } image)
            {
                continue; // cancelled: ask again
            }

            try
            {
                return ImportWithProgress(image);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine(ex.ToString());
                reason = $"Das Abbild '{Path.GetFileName(image)}' konnte nicht eingerichtet werden:\n{ex.Message}";
            }
        }
    }

    // Android: the system's file dialog gives content addresses, not files. The player copies an image (or the folders
    // of the CD as data/cd-ext) into the app's folder, which is reachable over USB; the game looks there.
    private static string? OfferFromFolder(string reason)
    {
        while (true)
        {
            var folder = AppPaths.DataDirectory();
            Directory.CreateDirectory(folder);
            var image = Directory.GetFiles(folder)
                .Where(f => Path.GetExtension(f).ToUpperInvariant() is ".CUE" or ".ISO" or ".MDF" or ".BIN")
                .OrderBy(f => Path.GetExtension(f).ToUpperInvariant() switch { ".CUE" => 0, ".ISO" => 1, ".MDF" => 2, _ => 3 })
                .FirstOrDefault();
            if (image is not null)
            {
                try
                {
                    return ImportWithProgress(image);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine(ex.ToString());
                    reason = $"Das Abbild '{Path.GetFileName(image)}' konnte nicht eingerichtet werden:\n{ex.Message}";
                }
            }

            var hint = $"Kopiere ein Abbild der CD (.cue mit .bin, .iso oder .mdf) nach\n{folder}\n" +
                       $"oder die Ordner der CD nach\n{Path.Combine(AppPaths.InstalledDataDirectory(), "cd-ext")}\n" +
                       "(z. B. per USB) und tippe dann auf „Erneut suchen“.";
            if (Ask(reason + "\n\n" + hint, "Erneut suchen") != ChooseButton)
            {
                return null;
            }

            var found = AppPaths.FindInstallation(null, null, AppContext.BaseDirectory, Environment.CurrentDirectory);
            if (Directory.Exists(found))
            {
                return found;
            }
        }
    }

    private static int Ask(string message, string chooseLabel = "CD-Abbild wählen …")
    {
        using var title = new Text(AppPaths.ApplicationName);
        using var text = new Text(message);
        using var choose = new Text(chooseLabel);
        using var quit = new Text("Beenden");
        var buttons = stackalloc SDL_MessageBoxButtonData[2];
        buttons[0] = new SDL_MessageBoxButtonData
        {
            flags = SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_RETURNKEY_DEFAULT,
            buttonID = ChooseButton,
            text = choose.Pointer,
        };
        buttons[1] = new SDL_MessageBoxButtonData
        {
            flags = SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_ESCAPEKEY_DEFAULT,
            buttonID = QuitButton,
            text = quit.Pointer,
        };
        var data = new SDL_MessageBoxData
        {
            flags = SDL_MessageBoxFlags.SDL_MESSAGEBOX_WARNING,
            title = title.Pointer,
            message = text.Pointer,
            numbuttons = 2,
            buttons = buttons,
        };
        var pressed = QuitButton;
        return SDL_ShowMessageBox(&data, &pressed) ? pressed : QuitButton;
    }

    private static string? PickImage()
    {
        using var name = new Text("CD-Abbild");
        using var pattern = new Text("iso;bin;cue;mdf;ISO;BIN;CUE;MDF");
        var filter = new SDL_DialogFileFilter { name = name.Pointer, pattern = pattern.Pointer };
        (_picked, _answered) = (null, false);
        SDL_ShowOpenFileDialog(&Picked, IntPtr.Zero, null, &filter, 1, (byte*)null, false);
        SDL_Event e;
        while (!Volatile.Read(ref _answered))
        {
            // the dialog answers through the event loop
            SDL_WaitEventTimeout(&e, 50);
        }

        return _picked;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Picked(IntPtr userdata, byte** files, int filter)
    {
        if (files == null)
        {
            Console.Error.WriteLine($"Dateiauswahl nicht möglich: {SDL_GetError()}");
        }
        else if (files[0] != null)
        {
            _picked = Marshal.PtrToStringUTF8((IntPtr)files[0]);
        }

        Volatile.Write(ref _answered, true);
    }

    // A small window with a bar while the files are copied.
    internal static string ImportWithProgress(string image)
    {
        SDL_Window* window;
        SDL_Renderer* renderer;
        if (!SDL_CreateWindowAndRenderer($"{AppPaths.ApplicationName}: Spieldaten einrichten", 480, 96, 0, &window, &renderer))
        {
            return DiscImport.Import(image, AppPaths.InstalledDataDirectory());
        }

        try
        {
            var share = 0.0;
            var work = Task.Run(() => DiscImport.Import(image, AppPaths.InstalledDataDirectory(), new Reporter(v => Volatile.Write(ref share, v))));
            SDL_Event e;
            while (!work.IsCompleted)
            {
                while (SDL_PollEvent(&e))
                {
                    // closing the window does not stop the copy; the folder appears only when it is complete
                }

                SDL_SetRenderDrawColor(renderer, 24, 36, 52, 255);
                SDL_RenderClear(renderer);
                var frame = new SDL_FRect { x = 24, y = 38, w = 432, h = 20 };
                SDL_SetRenderDrawColor(renderer, 60, 80, 100, 255);
                SDL_RenderFillRect(renderer, &frame);
                var bar = new SDL_FRect { x = 24, y = 38, w = (float)(432 * Volatile.Read(ref share)), h = 20 };
                SDL_SetRenderDrawColor(renderer, 40, 150, 170, 255);
                SDL_RenderFillRect(renderer, &bar);
                SDL_RenderPresent(renderer);
                SDL_Delay(30);
            }

            return work.GetAwaiter().GetResult();
        }
        finally
        {
            SDL_DestroyRenderer(renderer);
            SDL_DestroyWindow(window);
        }
    }

    private sealed class Reporter(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    // A zero-terminated UTF-8 string for SDL, freed afterwards.
    private sealed class Text : IDisposable
    {
        public Text(string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value + "\0");
            Pointer = (byte*)NativeMemory.Alloc((nuint)bytes.Length);
            bytes.CopyTo(new Span<byte>(Pointer, bytes.Length));
        }

        public byte* Pointer { get; private set; }

        public void Dispose()
        {
            NativeMemory.Free(Pointer);
            Pointer = null;
        }
    }
}
