using MeltySynth;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Ui;

namespace OpenHolidayIsland.Core.Media;

/// <summary>
/// Feeds the mixer with the original sound effects (SOUND/*.WAV), the film sound and the music
/// (MUSIK/*.MID): with a SoundFont bank it is computed while it plays, without one the own synthesizer renders
/// the whole title. Both are prepared in the background.
/// </summary>
public sealed class GameAudio
{
    private readonly GameDataInstallation _installation;
    private readonly AudioMixer _mixer;
    private readonly Action<string> _warn;
    private readonly Dictionary<string, PcmAudio?> _effects = [];
    private Task<Music?>? _rendering;
    private (string File, string? Bank) _preparing;
    private (string File, string? Bank) _playing = (string.Empty, null);
    private bool _started;

    /// <summary>The tune has played to its end (the game music does not loop: the interface picks the next one).</summary>
    public bool MusicEnded => _started && _rendering is null && !_mixer.MusicPlaying;
    private (string Path, SoundFont Bank)? _bank; // kept for the next title

    public GameAudio(GameDataInstallation installation, AudioMixer mixer, Action<string>? warn = null)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(mixer);
        _installation = installation;
        _mixer = mixer;
        _warn = warn ?? (_ => { });
    }

    /// <summary>The running background rendering of a music track, if any.</summary>
    public Task? Rendering => _rendering;

    public void Play(string name)
    {
        if (!_effects.TryGetValue(name, out var effect))
        {
            effect = Load(name.Contains('/', StringComparison.Ordinal) ? $"{name}.WAV" : $"SOUND/{name}.WAV", PcmAudio.ReadWave);
            _effects[name] = effect;
        }

        if (effect is not null)
        {
            _mixer.PlayEffect(effect);
        }
    }

    /// <summary>Starts the sound track of a film; null stops it.</summary>
    public void PlayMovie(PcmAudio? audio) => _mixer.PlayMovie(audio);

    /// <summary>
    /// Follows the settings; an empty file name stops the music. <paramref name="soundFont"/> is the bank to play
    /// it with, null for the own synthesizer.
    /// </summary>
    /// <param name="once">
    /// The tune plays once and then stays silent (the end of the game). Otherwise a tune that has ended starts
    /// again unless the caller has chosen the next one (see <see cref="MusicEnded"/>).
    /// </param>
    public void Update(UiSettings settings, string musicFile, string? soundFont = null, bool once = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(musicFile);
        var music = _mixer.MoviePlaying ? settings.MusicVolume / 5 : settings.MusicVolume;
        _mixer.SetGains(AudioMixer.Gain(settings.SoundVolume), AudioMixer.Gain(music));
        var wanted = (File: musicFile, Bank: soundFont);
        if (MusicEnded && !once && wanted == _playing)
        {
            _playing = (string.Empty, null); // the only tune of the sequence starts again
        }

        if (musicFile.Length == 0)
        {
            _started = false;
            if (_playing.File.Length > 0)
            {
                _mixer.PlayMusic(null);
                _playing = (string.Empty, null);
            }
        }
        else if (wanted != _playing && _rendering is null)
        {
            _preparing = wanted;
            _rendering = Task.Run(() => Prepare(musicFile, soundFont, once));
        }

        if (_rendering is { IsCompleted: true } done)
        {
            _rendering = null;
            _playing = _preparing;
            _started = false;
            if (done.IsFaulted)
            {
                _warn($"{_preparing.File}: {done.Exception.GetBaseException().Message}");
            }
            else if (wanted == _preparing && done.Result is { } ready)
            {
                if (ready.Stream is not null)
                {
                    _mixer.PlayStream(ready.Stream);
                }
                else
                {
                    _mixer.PlayMusic(ready.Audio, loop: false);
                }

                _started = true;
            }
        }
    }

    private Music? Prepare(string musicFile, string? soundFont, bool once)
    {
        // an audio track of the disc (CDAUDIO/TRACKnn.WAV), not a MIDI file
        if (musicFile.EndsWith(".WAV", StringComparison.OrdinalIgnoreCase))
        {
            return Load(musicFile, PcmAudio.ReadWave) is { } track ? new Music(track, null, once) : null;
        }

        if (soundFont is not null && WithBank(musicFile, soundFont, once) is { } stream)
        {
            return new Music(null, stream, once);
        }

        return Load($"MUSIK/{musicFile}", s => MidiSynthesizer.Render(s)) is { } audio ? new Music(audio, null, once) : null;
    }

    // A bank that cannot be read leaves the music to the own synthesizer.
    private SoundFontMusic? WithBank(string musicFile, string soundFont, bool once)
    {
        try
        {
            if (_bank?.Path != soundFont)
            {
                _bank = (soundFont, new SoundFont(soundFont));
            }

            using var midi = _installation.Files.OpenRead($"{_installation.RootPrefix}MUSIK/{musicFile}");
            return new SoundFontMusic(_bank.Value.Bank, midi, _mixer.SampleRate, loop: false);
        }
        catch (Exception ex)
        {
            // MeltySynth reports damaged files with various exception types
            _warn($"{soundFont}: {ex.Message}");
            return null;
        }
    }

    private PcmAudio? Load(string relative, Func<Stream, PcmAudio> read)
    {
        try
        {
            using var stream = _installation.Files.OpenRead(_installation.RootPrefix + relative);
            return read(stream);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            _warn($"{relative}: {ex.Message}");
            return null;
        }
    }

    private sealed record Music(PcmAudio? Audio, IMusicStream? Stream, bool Once);
}
