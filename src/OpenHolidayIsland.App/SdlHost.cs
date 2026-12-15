using System.Diagnostics;
using System.Runtime.InteropServices;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Media;
using OpenHolidayIsland.Core.Platform;
using OpenHolidayIsland.Core.Ui;
using SDL;
using static SDL.SDL3;

namespace OpenHolidayIsland.App;

/// <summary>
/// The SDL frontend: the whole game screen (windows, map, input logic) lives in <see cref="GameUi"/> of
/// OpenHolidayIsland.Core and renders into a framebuffer. This class shows that framebuffer scaled by a whole
/// factor (the modern interface renders it in display pixels already), forwards mouse and keyboard and opens the sound output.
/// </summary>
internal sealed unsafe class SdlHost : IDisposable
{
    private const int FrameMilliseconds = 16;
    private const int ScreenshotFrame = 20;

    private readonly GameUi _ui;
    private readonly StartOptions _options;
    private readonly KeyboardInput _keyboard = new();
    private readonly PointerInput _pointer = new();
    private readonly TouchInput _touch = new();
    private readonly GamepadInput _gamepad = new();
    private SDL_Gamepad* _pad;
    private (int X, int Y) _warped = (-1, -1);
    private readonly HashSet<string> _reported = [];
    private SDL_Window* _window;
    private SDL_Renderer* _renderer;
    private SDL_Texture* _texture;
    private int _textureWidth;
    private int _textureHeight;
    private ViewScaling _view = new(1, ViewScaling.MinWidth, ViewScaling.MinHeight);
    private double _densityX = 1;
    private double _densityY = 1;
    private (double Wanted, bool Modern, int Lines) _applied;
    private bool _fullscreen;
    private bool _exposed = true;
    private bool _running = true;
    private volatile bool _interrupted;

    private SdlHost(GameUi ui, StartOptions options)
    {
        _ui = ui;
        _options = options;
    }

    public static int Run(StartOptions options)
    {
        SDL_SetAppMetadata(AppPaths.ApplicationName, "0.1", "openholidayisland");
        if (options.Touch)
        {
            SDL_SetHint("SDL_MOUSE_TOUCH_EVENTS", "1"); // the mouse plays a finger
        }

        if (!SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO | SDL_InitFlags.SDL_INIT_GAMEPAD))
        {
            Console.Error.WriteLine($"SDL konnte nicht gestartet werden: {SDL_GetError()}");
            return 1;
        }

        try
        {
            if (options is { ImportOnly: true, Import: { } only })
            {
                // for the installer: set up the data, show a message if it fails, and quit
                if (TryImport(only, window: true) is not null)
                {
                    return 0;
                }

                SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, AppPaths.ApplicationName,
                    $"Die Spieldaten konnten nicht aus '{only}' eingerichtet werden. Beim ersten Start fragt das Spiel erneut danach.", null);
                return 1;
            }

            var ui = LoadUi(options, out var failure);
            if (ui is null && failure is not null && options.Screenshot is null && SdlSetup.Offer(failure) is { } folder)
            {
                options = options with { Install = folder };
                ui = LoadUi(options, out failure);
            }

            if (ui is null)
            {
                if (failure is not null && options.Screenshot is null)
                {
                    SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, AppPaths.ApplicationName, failure, null);
                }

                return 1;
            }

            using var host = new SdlHost(ui, options);
            return host.OpenWindow() ? host.Loop() : 1;
        }
        finally
        {
            SDL_Quit();
        }
    }

    /// <summary>
    /// Sets up the game data from a disc image (<c>--import</c>); null if that fails. With a window the progress shows in
    /// it, otherwise (screenshot runs, tests) on the console.
    /// </summary>
    private static string? TryImport(string image, bool window)
    {
        try
        {
            Console.WriteLine($"Richte die Spieldaten aus '{image}' ein …");
            if (window)
            {
                return SdlSetup.ImportWithProgress(image);
            }

            var last = -1;
            var folder = DiscImport.Import(image, AppPaths.InstalledDataDirectory(), new Reporter(share =>
            {
                var percent = (int)(share * 100);
                if (percent / 10 != last / 10)
                {
                    last = percent;
                    Console.WriteLine($"  {percent} %");
                }
            }));
            Console.WriteLine($"Spieldaten in '{folder}' eingerichtet.");
            return folder;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Abbild nicht eingerichtet: {ex.Message}");
            return null;
        }
    }

    private static GameUi? LoadUi(StartOptions options, out string? failure)
    {
        failure = null;
        if (options.Import is { } image && TryImport(image, options.Screenshot is null) is { } folder)
        {
            options = options with { Install = options.Install ?? folder };
        }

        var install = AppPaths.FindInstallation(
            options.Install,
            Environment.GetEnvironmentVariable(AppPaths.DataVariable) ?? Environment.GetEnvironmentVariable("OPENHOLIDAY_DATA"),
            AppContext.BaseDirectory,
            Environment.CurrentDirectory);
        var saves = AppPaths.SaveDirectory();
        try
        {
            if (AppPaths.ImportFormerDataDirectory())
            {
                Console.WriteLine($"Daten des früheren Ordners '{AppPaths.FormerDataDirectory()}' nach '{AppPaths.DataDirectory()}' übernommen.");
            }

            if (AppPaths.ImportSaves(AppPaths.GodotSaveDirectory(), saves))
            {
                Console.WriteLine($"Spielstände der Godot-Version nach '{saves}' übernommen.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Alte Spielstände nicht übernommen: {ex.Message}");
        }

        try
        {
            return new GameUi(install, saves) { SmoothTransitions = true, TouchMode = options.Touch };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            var message = $"Spieldaten konnten nicht aus '{install}' geladen werden:\n{ex.Message}\n\n" +
                          $"Start mit --install=PFAD oder Umgebungsvariable {AppPaths.DataVariable}, " +
                          "oder einmal mit --import=ABBILD (.iso, .bin, .cue, .mdf der CD) zum Einrichten.";
            failure = message;
            return null;
        }
    }

    private bool OpenWindow()
    {
        var width = 1280;
        var height = 960;
        SDL_Rect usable;
        if (SDL_GetDisplayUsableBounds(SDL_GetPrimaryDisplay(), &usable) && usable.w > 0 && usable.h > 0)
        {
            width = Math.Clamp(width, ViewScaling.MinWidth, Math.Max(ViewScaling.MinWidth, usable.w));
            height = Math.Clamp(height, ViewScaling.MinHeight, Math.Max(ViewScaling.MinHeight, usable.h));
        }

        _ui.Settings.Fullscreen = _options.Fullscreen ?? _ui.Settings.Fullscreen;
        _fullscreen = _ui.Settings.Fullscreen;
        var flags = SDL_WindowFlags.SDL_WINDOW_RESIZABLE | SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY;
        if (_fullscreen)
        {
            flags |= SDL_WindowFlags.SDL_WINDOW_FULLSCREEN;
        }

        SDL_Window* window;
        SDL_Renderer* renderer;
        if (!SDL_CreateWindowAndRenderer(
                $"{AppPaths.ApplicationName} {AppPaths.Version}",
                width,
                height,
                flags,
                &window,
                &renderer))
        {
            Console.Error.WriteLine($"Fenster konnte nicht geöffnet werden: {SDL_GetError()}");
            return false;
        }

        _window = window;
        _renderer = renderer;
        SDL_SetWindowMinimumSize(_window, ViewScaling.MinWidth, ViewScaling.MinHeight);
        SDL_SetRenderVSync(_renderer, 1);
        Resize();
        return true;
    }

    private int Loop()
    {
        var mixer = new AudioMixer();
        using var output = SdlAudioOutput.TryOpen(mixer);
        var audio = new GameAudio(_ui.Installation, mixer, warning => Console.Error.WriteLine(warning));
        _ui.SoundRequested += audio.Play;
        _ui.MovieAudioRequested += audio.PlayMovie;
        _ui.QuitRequested += () => _running = false;
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Interrupt);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Interrupt);
        Guard(StartGame);
        _ui.StartUpdateCheck(_options.NoUpdateCheck || _options.Screenshot is not null);

        var clock = Stopwatch.StartNew();
        var last = clock.Elapsed;
        var frames = 0;
        while (_running)
        {
            WaitForEvents(clock, last);
            if (_interrupted && _running)
            {
                _running = false;
                Guard(_ui.Quit);
            }

            var now = clock.Elapsed;
            var seconds = (now - last).TotalSeconds;
            last = now;
            if (!_running)
            {
                break;
            }

            if (_pad != null)
            {
                Guard(() => _gamepad.Update(
                    _ui,
                    seconds,
                    Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX),
                    Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY),
                    Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX),
                    Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY)));
            }

            if (_gamepad.Active && (_ui.MouseX, _ui.MouseY) != _warped)
            {
                // the pointer is the system's: put it where the controller has moved it
                _warped = (_ui.MouseX, _ui.MouseY);
                var factor = _view.Factor > 0 ? _view.Factor : 1;
                SDL_WarpMouseInWindow(_window, (float)(((_warped.X + 0.5) * factor) / _densityX), (float)(((_warped.Y + 0.5) * factor) / _densityY));
            }

            Guard(() => _touch.Update(_ui, seconds));
            Guard(() => _ui.Update(seconds));
            if (_applied != (_ui.Settings.UiScale, _ui.Settings.Modern, LinesPerStep))
            {
                Resize(); // another size or look was chosen in the options
            }

            if (_fullscreen != _ui.Settings.Fullscreen)
            {
                // no display mode is set: the whole screen at its own resolution
                _fullscreen = _ui.Settings.Fullscreen;
                SDL_SetWindowFullscreen(_window, _fullscreen);
            }

            Guard(() =>
            {
                if (audio.MusicEnded)
                {
                    _ui.MusicFinished();
                }

                audio.Update(_ui.Settings, _ui.MusicFile, _ui.SoundFontFile, _ui.MusicOnce);
            });
            UpdateTextInput();

            // Debug aid: --screenshot=FILE saves the window after a few frames and quits.
            var shot = ++frames == ScreenshotFrame ? _options.Screenshot : null;
            if (_ui.Dirty || _exposed || shot is not null)
            {
                Guard(() => Present(shot));
            }

            if (shot is not null)
            {
                return File.Exists(shot) ? 0 : 1;
            }
        }

        if (_ui.StagedUpdate is { } staged)
        {
            Updater.Handoff(staged);
        }

        return 0;
    }

    /// <summary>Ctrl+C or kill: leave through the normal way, so that the settings are saved.</summary>
    private void Interrupt(PosixSignalContext context)
    {
        context.Cancel = true;
        _interrupted = true;
    }

    private void StartGame()
    {
        if (_options.Scenario is { } wanted)
        {
            var scenario = _ui.Installation.EnumerateScenarios()
                .FirstOrDefault(s => s.Contains(wanted, StringComparison.OrdinalIgnoreCase));
            if (scenario is not null)
            {
                _ui.StartScenario(scenario);
            }
            else
            {
                Console.Error.WriteLine($"Szenario '{wanted}' nicht gefunden.");
            }
        }
        else if (!_options.NoIntro && _options.Screenshot is null)
        {
            _ui.PlayIntro();
        }
    }

    /// <summary>Handles events until the next frame is due, so that an idle game sleeps.</summary>
    private void WaitForEvents(Stopwatch clock, TimeSpan lastFrame)
    {
        SDL_Event e;
        while (_running)
        {
            var left = FrameMilliseconds - (int)(clock.Elapsed - lastFrame).TotalMilliseconds;
            if (left <= 0)
            {
                break;
            }

            if (SDL_WaitEventTimeout(&e, left))
            {
                var current = e;
                Guard(() => Handle(current));
            }
        }

        while (_running && SDL_PollEvent(&e))
        {
            var current = e;
            Guard(() => Handle(current));
        }
    }

    /// <summary>An error in the game logic is reported once and does not end the running game.</summary>
    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            if (_reported.Add($"{ex.GetType().Name}: {ex.Message}"))
            {
                Console.Error.WriteLine(ex.ToString());
            }
        }
    }

    private void Handle(SDL_Event e)
    {
        switch (e.Type)
        {
            case SDL_EventType.SDL_EVENT_QUIT:
                _running = false;
                _ui.Quit();
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED:
            case SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED:
                Resize();
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN:
            case SDL_EventType.SDL_EVENT_WINDOW_LEAVE_FULLSCREEN:
                // also switched by the window manager
                _fullscreen = e.Type == SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN;
                if (_ui.Settings.Fullscreen != _fullscreen)
                {
                    _ui.ToggleFullscreen();
                }

                Resize();
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_EXPOSED:
            case SDL_EventType.SDL_EVENT_RENDER_TARGETS_RESET:
                _exposed = true;
                break;
            case SDL_EventType.SDL_EVENT_RENDER_DEVICE_RESET:
                DestroyTexture();
                _ui.Invalidate();
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST:
                _keyboard.ReleaseAll(_ui);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION when FromMouse(e.motion.which):
                var (mx, my) = ToScreen(e.motion.x, e.motion.y);
                _ui.PointerMove(mx, my);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN when FromMouse(e.button.which):
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP when FromMouse(e.button.which):
                HandleButton(e.button);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                var (wx, wy) = ToScreen(e.wheel.mouse_x, e.wheel.mouse_y);
                var modifiers = SDL_GetModState();
                _pointer.Wheel(
                    _ui,
                    wx,
                    wy,
                    e.wheel.x,
                    e.wheel.y,
                    (modifiers & (SDL_Keymod.SDL_KMOD_CTRL | SDL_Keymod.SDL_KMOD_GUI)) != 0,
                    (modifiers & SDL_Keymod.SDL_KMOD_SHIFT) != 0);
                break;
            case SDL_EventType.SDL_EVENT_FINGER_DOWN:
            case SDL_EventType.SDL_EVENT_FINGER_MOTION:
            case SDL_EventType.SDL_EVENT_FINGER_UP:
                HandleFinger(e.Type, e.tfinger);
                break;
            case SDL_EventType.SDL_EVENT_FINGER_CANCELED:
                _touch.Cancel(_ui);
                break;
            case SDL_EventType.SDL_EVENT_PINCH_BEGIN:
                _pointer.PinchBegin();
                break;
            case SDL_EventType.SDL_EVENT_PINCH_UPDATE:
                _pointer.Pinch(_ui, _ui.MouseX, _ui.MouseY, e.pinch.scale);
                break;
            case SDL_EventType.SDL_EVENT_KEY_DOWN:
                // Alt+Enter is the other usual key for full screen
                var alt = (e.key.mod & SDL_Keymod.SDL_KMOD_ALT) != 0;
                if ((alt && SdlKeys.Map(e.key.key) == HostKey.Enter ? HostKey.F11 : SdlKeys.Map(e.key.key)) is { } down)
                {
                    _keyboard.Down(_ui, down, e.key.repeat);
                }

                break;
            case SDL_EventType.SDL_EVENT_KEY_UP:
                if (SdlKeys.Map(e.key.key) is { } up)
                {
                    _keyboard.Up(_ui, up);
                }

                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED:
                if (_pad == null)
                {
                    _pad = SDL_OpenGamepad(e.gdevice.which);
                }

                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED:
                if (_pad != null && SDL_GetGamepadID(_pad) == e.gdevice.which)
                {
                    _gamepad.ReleaseAll(_ui);
                    SDL_CloseGamepad(_pad);
                    _pad = null;
                }

                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
                if (PadKey((SDL_GamepadButton)e.gbutton.button) is { } pad)
                {
                    if (e.gbutton.down)
                    {
                        _gamepad.Press(_ui, pad);
                    }
                    else
                    {
                        _gamepad.Release(_ui, pad);
                    }
                }

                break;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                KeyboardInput.Text(_ui, e.text.GetText() ?? string.Empty);
                break;
        }
    }

    private static PadButton? PadKey(SDL_GamepadButton button) => button switch
    {
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH => PadButton.A,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST => PadButton.B,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST => PadButton.X,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH => PadButton.Y,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER => PadButton.LeftShoulder,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER => PadButton.RightShoulder,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START => PadButton.Start,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK => PadButton.Back,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP => PadButton.DPadUp,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN => PadButton.DPadDown,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT => PadButton.DPadLeft,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT => PadButton.DPadRight,
        _ => null,
    };

    private double Axis(SDL_GamepadAxis axis) => _pad == null ? 0 : SDL_GetGamepadAxis(_pad, axis) / 32767.0;

    private void HandleButton(SDL_MouseButtonEvent mouse)
    {
        UiButton? button = mouse.Button switch
        {
            SDLButton.SDL_BUTTON_LEFT => UiButton.Left,
            SDLButton.SDL_BUTTON_RIGHT => UiButton.Right,
            SDLButton.SDL_BUTTON_MIDDLE => UiButton.Middle,
            _ => null,
        };
        if (button is not { } b)
        {
            return;
        }

        var (x, y) = ToScreen(mouse.x, mouse.y);
        if (mouse.down)
        {
            _ui.PointerDown(x, y, b);
        }
        else
        {
            _ui.PointerUp(x, y, b);
        }
    }

    /// <summary>
    /// Mouse events that SDL makes from fingers are left out (the fingers come on their own), and with --touch so
    /// are those of the real mouse, which then arrive as a finger.
    /// </summary>
    private bool FromMouse(SDL_MouseID which) => which != SDL_TOUCH_MOUSEID && !_options.Touch;

    private void HandleFinger(SDL_EventType type, SDL_TouchFingerEvent finger)
    {
        if (!_ui.TouchMode)
        {
            _ui.TouchMode = true;
            Resize(); // larger for fingers
        }

        int width, height;
        if (!SDL_GetWindowSize(_window, &width, &height))
        {
            return;
        }

        var (x, y) = ToScreen(finger.x * width, finger.y * height);
        var id = (long)finger.fingerID;
        switch (type)
        {
            case SDL_EventType.SDL_EVENT_FINGER_DOWN:
                _touch.Down(_ui, id, x, y);
                break;
            case SDL_EventType.SDL_EVENT_FINGER_MOTION:
                _touch.Move(_ui, id, x, y);
                break;
            default:
                _touch.Up(_ui, id, x, y);
                break;
        }
    }

    /// <summary>Fingers want everything as large as the original screen allows.</summary>
    private int LinesPerStep => _ui.TouchMode ? 1 : _ui.Settings.LinesPerSizeStep;

    private void UpdateTextInput()
    {
        var wanted = KeyboardInput.IsTyping(_ui);
        if (wanted == (bool)SDL_TextInputActive(_window))
        {
            return;
        }

        if (wanted)
        {
            SDL_StartTextInput(_window);
        }
        else
        {
            SDL_StopTextInput(_window);
        }
    }

    /// <summary>Mouse positions are in window units, which differ from pixels on scaled displays.</summary>
    private (int X, int Y) ToScreen(float x, float y) => _view.ToScreen(x * _densityX, y * _densityY);

    private void Resize()
    {
        int pixelWidth, pixelHeight, width, height;
        if (!SDL_GetRenderOutputSize(_renderer, &pixelWidth, &pixelHeight) ||
            !SDL_GetWindowSize(_window, &width, &height) ||
            pixelWidth <= 0 || pixelHeight <= 0 || width <= 0 || height <= 0)
        {
            return;
        }

        _densityX = (double)pixelWidth / width;
        _densityY = (double)pixelHeight / height;
        _applied = (_ui.Settings.UiScale, _ui.Settings.Modern, LinesPerStep);
        _view = ViewScaling.Fit(pixelWidth, pixelHeight, _options.Scale, _applied.Wanted, _applied.Modern, _applied.Lines);
        _ui.PixelScale = _view.Factor; // the modern interface renders in display pixels
        _ui.ScaleChoices = _options.Scale is null ? ViewScaling.Choices(pixelWidth, pixelHeight) : [];
        _ui.SetScreenSize(_view.Width, _view.Height);
        _ui.MapEnlargement = _options.Scale is null
            ? ViewScaling.LargestWhole(pixelWidth, pixelHeight) / _view.Factor
            : 1;
        _ui.Invalidate();
    }

    private void Present(string? screenshot)
    {
        if (_ui.Dirty || _texture == null)
        {
            Upload(_ui.Render());
        }

        SDL_SetRenderDrawColor(_renderer, 0, 0, 0, 255);
        SDL_RenderClear(_renderer);
        // a frame in display pixels is shown as it is; the original one is enlarged, filtered unless by a whole factor
        var shown = (float)(_ui.Width * _view.Factor);
        var enlargement = Math.Abs(shown - _textureWidth) <= 1 ? 1 : shown / _textureWidth;
        SDL_SetTextureScaleMode(_texture, Math.Abs(enlargement - Math.Round(enlargement)) < 0.001
            ? SDL_ScaleMode.SDL_SCALEMODE_NEAREST
            : SDL_ScaleMode.SDL_SCALEMODE_LINEAR);
        var target = new SDL_FRect
        {
            x = 0,
            y = 0,
            w = enlargement == 1 ? _textureWidth : shown,
            h = enlargement == 1 ? _textureHeight : (float)(_ui.Height * _view.Factor),
        };
        SDL_RenderTexture(_renderer, _texture, null, &target);
        if (screenshot is not null)
        {
            SaveScreenshot(screenshot);
        }

        SDL_RenderPresent(_renderer);
        _exposed = false;
    }

    private void Upload(RgbaImage frame)
    {
        if (_texture == null || frame.Width != _textureWidth || frame.Height != _textureHeight)
        {
            DestroyTexture();

            // ABGR8888 packed on little endian is the byte order R, G, B, A of RgbaImage.
            _texture = SDL_CreateTexture(
                _renderer,
                SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888,
                SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING,
                frame.Width,
                frame.Height);
            if (_texture == null)
            {
                throw new InvalidOperationException($"Textur: {SDL_GetError()}");
            }

            SDL_SetTextureBlendMode(_texture, SDL_BlendMode.SDL_BLENDMODE_NONE);
            _textureWidth = frame.Width;
            _textureHeight = frame.Height;
        }

        fixed (byte* pixels = frame.Pixels)
        {
            SDL_UpdateTexture(_texture, null, (IntPtr)pixels, frame.Width * 4);
        }
    }

    /// <summary>Reads back what the renderer has drawn (before it is presented).</summary>
    private void SaveScreenshot(string file)
    {
        var read = SDL_RenderReadPixels(_renderer, null);
        var surface = read == null ? null : SDL_ConvertSurface(read, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888);
        SDL_DestroySurface(read);
        if (surface == null)
        {
            throw new InvalidOperationException($"Bildschirmfoto: {SDL_GetError()}");
        }

        try
        {
            var image = new RgbaImage(surface->w, surface->h);
            for (var y = 0; y < surface->h; y++)
            {
                new ReadOnlySpan<byte>((byte*)surface->pixels + ((long)y * surface->pitch), surface->w * 4)
                    .CopyTo(image.Pixels.AsSpan(y * surface->w * 4));
            }

            PngEncoder.Save(file, image);
        }
        finally
        {
            SDL_DestroySurface(surface);
        }
    }

    private void DestroyTexture()
    {
        if (_texture != null)
        {
            SDL_DestroyTexture(_texture);
            _texture = null;
        }
    }

    public void Dispose()
    {
        DestroyTexture();
        if (_renderer != null)
        {
            SDL_DestroyRenderer(_renderer);
            _renderer = null;
        }

        if (_window != null)
        {
            SDL_DestroyWindow(_window);
            _window = null;
        }
    }

    // Reports at once on the copying thread (Progress<T> would post to the thread pool).
    private sealed class Reporter(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
