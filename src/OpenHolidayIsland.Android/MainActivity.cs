using Android.App;
using Android.Content.PM;
using OpenHolidayIsland.App;
using OpenHolidayIsland.Core.Platform;
using Org.Libsdl.App;

namespace OpenHolidayIsland.Droid;

/// <summary>
/// The game on Android: SDL's activity starts <see cref="Main"/> on its own thread, which runs the same host as on the
/// desktop. Game data and saves live in the app's external folder (reachable over USB). Not original.
/// </summary>
[Activity(
    Label = "OpenHolidayIsland",
    MainLauncher = true,
    Exported = true,
    Icon = "@mipmap/appicon",
    Theme = "@android:style/Theme.NoTitleBar.Fullscreen",
    LaunchMode = LaunchMode.SingleInstance,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize |
                           ConfigChanges.ScreenLayout | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden |
                           ConfigChanges.Navigation | ConfigChanges.UiMode)]
public sealed class MainActivity : SDLActivity
{
    protected override string[] GetLibraries() => ["SDL3"];

    protected override void Main()
    {
        AppPaths.UserDataRootOverride = GetExternalFilesDir(null)?.AbsolutePath ?? FilesDir?.AbsolutePath;
        SdlHost.Run(new StartOptions(null, null, null, NoIntro: false, Screenshot: null, Fullscreen: true, NoUpdateCheck: true));
    }
}
