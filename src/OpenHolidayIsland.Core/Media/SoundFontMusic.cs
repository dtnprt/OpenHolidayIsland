using MeltySynth;

namespace OpenHolidayIsland.Core.Media;

/// <summary>Music that is computed while it plays.</summary>
public interface IMusicStream
{
    /// <summary>Fills interleaved stereo frames, in the range of 16 bit samples, at the mixer's sample rate.</summary>
    void Read(Span<float> stereo);

    /// <summary>A tune that does not loop has played to its end.</summary>
    bool Ended { get; }
}

/// <summary>
/// A MIDI file played with a SoundFont 2 bank (MeltySynth), endlessly repeated. The original left the sound to
/// the sound card; without a bank the game uses <see cref="MidiSynthesizer"/>.
/// </summary>
public sealed class SoundFontMusic : IMusicStream
{
    // MeltySynth delivers about -0.7..0.7 for most original titles (FluidR3: up to 1.2); this keeps them about as
    // loud as the own synthesizer.
    private const float Level = 36_000;

    private readonly MidiFileSequencer _sequencer;
    private float[] _left = [];
    private float[] _right = [];

    public SoundFontMusic(SoundFont bank, Stream midi, int sampleRate, bool loop = true)
    {
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(midi);
        _sequencer = new MidiFileSequencer(new Synthesizer(bank, sampleRate));
        _sequencer.Play(new MidiFile(midi), loop);
    }

    public bool Ended => _sequencer.EndOfSequence;

    public void Read(Span<float> stereo)
    {
        var frames = stereo.Length / 2;
        if (_left.Length < frames)
        {
            _left = new float[frames];
            _right = new float[frames];
        }

        _sequencer.Render(_left.AsSpan(0, frames), _right.AsSpan(0, frames));
        for (var i = 0; i < frames; i++)
        {
            stereo[2 * i] = _left[i] * Level;
            stereo[(2 * i) + 1] = _right[i] * Level;
        }
    }
}

/// <summary>The SoundFont banks the player can choose from.</summary>
public static class SoundFonts
{
    /// <summary>The setting that takes the first bank found.</summary>
    public const string Automatic = "auto";

    /// <summary>The setting that keeps the own synthesizer.</summary>
    public const string BuiltIn = "";

    /// <summary>
    /// Where banks are looked for: <c>soundfonts</c> beside the save games and beside the program, then the
    /// system folders of Linux.
    /// </summary>
    public static IEnumerable<string> Folders(string saveDirectory)
    {
        if (Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(saveDirectory)) is { Length: > 0 } user)
        {
            yield return Path.Combine(user, "soundfonts");
        }

        yield return Path.Combine(AppContext.BaseDirectory, "soundfonts");
        if (OperatingSystem.IsLinux())
        {
            yield return "/usr/share/soundfonts";
            yield return "/usr/share/sounds/sf2";
        }
    }

    /// <summary>All *.sf2 files of the folders, folder by folder and by name.</summary>
    public static IReadOnlyList<string> Find(IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true };
        return folders
            .Where(Directory.Exists)
            .SelectMany(f => Directory.EnumerateFiles(f, "*.sf2", options).Order(StringComparer.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>The bank for a setting; null for the own synthesizer. A bank that is gone counts as automatic.</summary>
    public static string? Resolve(string? setting, IReadOnlyList<string> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        return setting == BuiltIn ? null
            : setting is not null && setting != Automatic && File.Exists(setting) ? setting
            : found.Count > 0 ? found[0] : null;
    }
}
