using System.Globalization;

namespace OpenHolidayIsland.Core.Platform;

/// <summary>
/// Command line of the game: --install=PATH, --scenario=NAME, --scale=N, --fullscreen, --window, --nointro,
/// --screenshot=FILE, --import=IMAGE (sets up the data from a disc image first), --import-only (with --import: set up and quit,
/// for the installer), --touch (finger controls; the mouse
/// acts as a finger).
/// </summary>
public sealed record StartOptions(string? Install, string? Scenario, int? Scale, bool NoIntro, string? Screenshot, bool? Fullscreen = null, bool NoUpdateCheck = false, string? Import = null, bool Touch = false, bool ImportOnly = false)
{
    public const string Usage =
        "OpenHolidayIsland [--install=PFAD] [--scenario=NAME] [--scale=N] [--fullscreen|--window] [--nointro] " +
        "[--screenshot=DATEI.png] [--no-update-check] [--import=ABBILD.iso|.bin|.cue|.mdf [--import-only]] [--touch]";

    public static StartOptions Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        string? Value(string name)
        {
            var prefix = $"--{name}=";
            return arguments.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        }

        return new StartOptions(
            Value("install"),
            Value("scenario"),
            int.TryParse(Value("scale"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var scale) ? scale : null,
            arguments.Contains("--nointro"),
            Value("screenshot"),
            arguments.Contains("--fullscreen") ? true : arguments.Contains("--window") ? false : null,
            arguments.Contains("--no-update-check"),
            Value("import"),
            arguments.Contains("--touch"),
            arguments.Contains("--import-only"));
    }
}
